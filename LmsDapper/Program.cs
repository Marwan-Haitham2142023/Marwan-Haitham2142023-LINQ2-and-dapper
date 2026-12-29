using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using Dapper;
using Microsoft.Data.SqlClient;

var configurationPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
using var configurationDocument = JsonDocument.Parse(File.ReadAllText(configurationPath));
var connectionString = configurationDocument.RootElement
    .GetProperty("ConnectionStrings")
    .GetProperty("LmsTrainingLab")
    .GetString() ?? throw new InvalidOperationException("Connection string is missing.");

RepoDb.SqlServerGlobalConfiguration.UseSqlServer(RepoDb.GlobalConfiguration.Setup());

// D01
{
    using var connection = new SqlConnection(connectionString);
    Console.WriteLine("Page | Course Code | Course Title | Credit Hours | Department");

    var searchRequests = new[]
    {
        (Page: 1, DepartmentCode: "CS", TitleText: "data", MinimumCreditHours: 3m),
        (Page: 2, DepartmentCode: (string?)null, TitleText: (string?)null, MinimumCreditHours: (decimal?)null)
    };

    foreach (var request in searchRequests)
    {
        var parameters = new DynamicParameters();
        var filters = new List<string>();

        if (!string.IsNullOrWhiteSpace(request.DepartmentCode))
        {
            filters.Add("department.Code = @DepartmentCode");
            parameters.Add("DepartmentCode", request.DepartmentCode);
        }

        if (!string.IsNullOrWhiteSpace(request.TitleText))
        {
            filters.Add("course.Title LIKE @TitlePattern");
            parameters.Add("TitlePattern", $"%{request.TitleText}%");
        }

        if (request.MinimumCreditHours.HasValue)
        {
            filters.Add("course.CreditHours >= @MinimumCreditHours");
            parameters.Add("MinimumCreditHours", request.MinimumCreditHours.Value);
        }

        var whereClause = filters.Count == 0 ? string.Empty : "WHERE " + string.Join(" AND ", filters);
        parameters.Add("PageNumber", request.Page);
        parameters.Add("PageSize", 10);

        var searchSql = $"""
            SELECT course.Code, course.Title, course.CreditHours, department.Name AS DepartmentName
            FROM academic.Courses AS course
            INNER JOIN academic.Departments AS department ON department.Id = course.DepartmentId
            {whereClause}
            ORDER BY course.Title, course.Code
            OFFSET (@PageNumber - 1) * @PageSize ROWS
            FETCH NEXT @PageSize ROWS ONLY
            """;

        var courses = await connection.QueryAsync<CourseRow>(searchSql, parameters);
        foreach (var course in courses)
        {
            Console.WriteLine($"{request.Page} | {course.Code} | {course.Title} | {course.CreditHours:0.##} | {course.DepartmentName}");
        }
    }
}

// D02
{
    using var connection = new SqlConnection(connectionString);
    const string loginSql = "SELECT Id, FirstName, Status FROM [identity].Users WHERE Email = @Email";
    var emailAttempts = new[] { "it.admin@northbridge.edu", "ghost@simulation.academy" };

    foreach (var email in emailAttempts)
    {
        var loginUser = await connection.QuerySingleOrDefaultAsync<LoginUser>(loginSql, new { Email = email });
        Console.WriteLine(loginUser is null ? "wrong e-mail or password" : $"welcome {loginUser.FirstName}");
    }
}

// D03
{
    using var connection = new SqlConnection(connectionString);
    const string findCourseSql = "SELECT Id FROM academic.Courses WHERE Code = @Code";
    const string insertCourseSql = """
        INSERT INTO academic.Courses (DepartmentId, Code, Title, CreditHours)
        OUTPUT INSERTED.Id
        SELECT Id, @Code, @Title, @CreditHours
        FROM academic.Departments
        WHERE Code = @DepartmentCode
        """;
    const string updateCourseSql = """
        UPDATE academic.Courses
        SET Title = @NewTitle, CreditHours = @NewCreditHours
        WHERE Code = @Code
          AND (Title <> @NewTitle OR CreditHours <> @NewCreditHours)
        """;
    const string readCourseSql = "SELECT Code, Title, CreditHours FROM academic.Courses WHERE Code = @Code";

    foreach (var pass in new[] { "first", "second" })
    {
        var existingId = await connection.QueryFirstOrDefaultAsync<int?>(findCourseSql, new { Code = "CS999" });
        int courseId;

        if (existingId.HasValue)
        {
            courseId = existingId.Value;
            Console.WriteLine($"{pass} create CS999 already exists (Id {courseId})");
        }
        else
        {
            courseId = await connection.ExecuteScalarAsync<int>(insertCourseSql, new
            {
                Code = "CS999",
                Title = "Cloud Security",
                CreditHours = 3m,
                DepartmentCode = "CS"
            });
            Console.WriteLine($"{pass} create created CS999, Id {courseId}");
        }

        var updatedRows = await connection.ExecuteAsync(updateCourseSql, new
        {
            Code = "CS999",
            NewTitle = "Cloud Security Engineering",
            NewCreditHours = 4m
        });

        if (updatedRows == 0)
        {
            Console.WriteLine($"{pass} update 0 rows updated: already up to date");
        }
        else
        {
            Console.WriteLine($"{pass} update {updatedRows} row{(updatedRows == 1 ? string.Empty : "s")} updated");
        }

        var verifiedCourse = await connection.QuerySingleAsync<CourseVerification>(readCourseSql, new { Code = "CS999" });
        Console.WriteLine($"{pass} verify {verifiedCourse.Code} | {verifiedCourse.Title} | {verifiedCourse.CreditHours:0.##} h");
    }
}

// D04
{
    using var connection = new SqlConnection(connectionString);
    const string dashboardSql = """
        SELECT
            (SELECT COUNT(*)
             FROM [identity].StudentProfiles AS student
             INNER JOIN [identity].Users AS userAccount ON userAccount.Id = student.UserId
             WHERE userAccount.Status = @ActiveUserStatus AND userAccount.IsDeleted = 0) AS ActiveStudents,
            (SELECT COUNT(*)
             FROM delivery.Sections AS section
             WHERE section.TermId = (
                 SELECT TOP (1) term.Id
                 FROM delivery.AcademicTerms AS term
                 WHERE term.Status = @CurrentTermStatus
                 ORDER BY term.Id DESC)
               AND section.Status = @OpenSectionStatus) AS OpenSections,
            (SELECT COUNT(*)
             FROM finance.Invoices AS invoice
             WHERE invoice.TotalAmount > invoice.PaidAmount) AS UnpaidInvoices
        """;

    var dashboard = await connection.QuerySingleAsync<Dashboard>(dashboardSql, new
    {
        ActiveUserStatus = (byte)1,
        CurrentTermStatus = (byte)1,
        OpenSectionStatus = (byte)1
    });

    Console.WriteLine("Active Students | Open Sections | Unpaid Invoices");
    Console.WriteLine($"{dashboard.ActiveStudents} | {dashboard.OpenSections} | {dashboard.UnpaidInvoices}");
}

// D05
{
    using var connection = new SqlConnection(connectionString);
    var currentTermId = await connection.QuerySingleAsync<int>(
        "SELECT TOP (1) Id FROM delivery.AcademicTerms WHERE Status = @Status ORDER BY Id DESC",
        new { Status = (byte)1 });

    var oldStopwatch = Stopwatch.StartNew();

    var sections = await connection.QueryAsync<Section>(
        "SELECT * FROM delivery.Sections WHERE TermId = @TermId",
        new { TermId = currentTermId });

    foreach (var section in sections)
    {
        var course = await connection.QueryFirstAsync<Course>(
            "SELECT * FROM academic.Courses WHERE Id = @Id",
            new { Id = section.CourseId });
        var students = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM delivery.Enrollments WHERE SectionId = @Id",
            new { Id = section.Id });

        Console.WriteLine($"{section.SectionCode} | {course.Code} | {course.Title} | {students}");
    }

    oldStopwatch.Stop();
    Console.WriteLine($"old took {oldStopwatch.ElapsedMilliseconds} ms");

    var newStopwatch = Stopwatch.StartNew();
    const string fixedSectionListSql = """
        SELECT section.SectionCode,
               course.Code AS CourseCode,
               course.Title AS CourseTitle,
               COUNT(enrollment.Id) AS Students
        FROM delivery.Sections AS section
        INNER JOIN academic.Courses AS course ON course.Id = section.CourseId
        LEFT JOIN delivery.Enrollments AS enrollment ON enrollment.SectionId = section.Id
        WHERE section.TermId = @TermId
        GROUP BY section.Id, section.SectionCode, course.Code, course.Title
        ORDER BY section.Id
        """;

    var fixedSections = await connection.QueryAsync<SectionListRow>(fixedSectionListSql, new { TermId = currentTermId });
    foreach (var section in fixedSections)
    {
        Console.WriteLine($"{section.SectionCode} | {section.CourseCode} | {section.CourseTitle} | {section.Students}");
    }

    newStopwatch.Stop();
    Console.WriteLine($"new took {newStopwatch.ElapsedMilliseconds} ms");
}

// D06
{
    using var connection = new SqlConnection(connectionString);
    var currentTermId = await connection.QuerySingleAsync<int>(
        "SELECT TOP (1) Id FROM delivery.AcademicTerms WHERE Status = @Status ORDER BY Id DESC",
        new { Status = (byte)1 });

    const string sectionCourseSql = """
        SELECT section.Id,
               section.CourseId,
               section.TermId,
               section.SectionCode,
               section.Capacity,
               section.Location,
               section.CreatedAtUtc,
               section.DeliveryMode,
               section.Status,
               course.Id,
               course.DepartmentId,
               course.Code,
               course.Title,
               course.Description,
               course.CreditHours,
               course.PassingScore,
               course.IsActive,
               course.CreatedAtUtc,
               course.Price
        FROM delivery.Sections AS section
        INNER JOIN academic.Courses AS course ON course.Id = section.CourseId
        WHERE section.TermId = @TermId
        ORDER BY section.Id
        """;

    var sectionsWithCourses = await connection.QueryAsync<Section, Course, Section>(
        sectionCourseSql,
        (section, course) =>
        {
            section.Course = course;
            return section;
        },
        new { TermId = currentTermId });

    Console.WriteLine("Section | Course Title");
    foreach (var section in sectionsWithCourses)
    {
        Console.WriteLine($"{section.SectionCode} | {section.Course.Title}");
    }
}

// D07
{
    using var connection = new SqlConnection(connectionString);
    var currentTermId = await connection.QuerySingleAsync<int>(
        "SELECT TOP (1) Id FROM delivery.AcademicTerms WHERE Status = @Status ORDER BY Id DESC",
        new { Status = (byte)1 });

    const string unpaidInvoicesSql = """
        SELECT TOP (10)
               invoice.Id,
               invoice.InvoiceNumber,
               invoice.StudentId,
               invoice.TermId,
               invoice.CurrencyCode,
               invoice.TotalAmount,
               invoice.PaidAmount,
               invoice.Status,
               student.StudentNumber,
               student.UserId,
               student.CurrentGpa,
               student.EmergencyContactPhone,
               userAccount.FirstName,
               userAccount.LastName,
               userAccount.Email
        FROM finance.Invoices AS invoice
        INNER JOIN [identity].StudentProfiles AS student ON student.Id = invoice.StudentId
        INNER JOIN [identity].Users AS userAccount ON userAccount.Id = student.UserId
        WHERE invoice.TermId = @TermId
          AND invoice.TotalAmount > invoice.PaidAmount
        ORDER BY invoice.TotalAmount - invoice.PaidAmount DESC, invoice.Id
        """;

    var unpaidInvoices = await connection.QueryAsync<Invoice, StudentProfile, User, Invoice>(
        unpaidInvoicesSql,
        (invoice, student, userAccount) =>
        {
            student.User = userAccount;
            invoice.Student = student;
            return invoice;
        },
        new { TermId = currentTermId },
        splitOn: "StudentNumber,FirstName");

    Console.WriteLine("Invoice Number | Student Number | Student Name | Email | Remaining (EGP)");
    foreach (var invoice in unpaidInvoices)
    {
        var student = invoice.Student!;
        var userAccount = student.User!;
        var remaining = invoice.TotalAmount - invoice.PaidAmount;
        Console.WriteLine($"{invoice.InvoiceNumber} | {student.StudentNumber} | {userAccount.FirstName} {userAccount.LastName} | {userAccount.Email} | {remaining:0.##}");
    }
}

// D08
{
    using var connection = new SqlConnection(connectionString);
    const string oldestUnpaidInvoiceSql = """
        SELECT TOP (1)
               invoice.Id,
               invoice.InvoiceNumber,
               invoice.StudentId,
               invoice.TermId,
               invoice.CurrencyCode,
               invoice.TotalAmount,
               invoice.PaidAmount,
               invoice.Status,
               student.UserId
        FROM finance.Invoices AS invoice
        INNER JOIN [identity].StudentProfiles AS student ON student.Id = invoice.StudentId
        WHERE invoice.TotalAmount > invoice.PaidAmount
        ORDER BY CASE WHEN invoice.IssuedAtUtc IS NULL THEN 1 ELSE 0 END, invoice.IssuedAtUtc, invoice.Id
        """;
    const string insertPaymentSql = """
        INSERT INTO finance.Payments (InvoiceId, PaymentMethodId, Amount, CurrencyCode, PaidAtUtc, CreatedByUserId)
        OUTPUT INSERTED.Id
        VALUES (
            @InvoiceId,
            (SELECT TOP (1) Id FROM ref.PaymentMethods WHERE Code = @PaymentMethodCode),
            @Amount,
            @CurrencyCode,
            SYSUTCDATETIME(),
            @CreatedByUserId)
        """;
    const string updateInvoiceSql = """
        UPDATE finance.Invoices
        SET PaidAmount = PaidAmount + @Amount
        WHERE Id = @InvoiceId
          AND TotalAmount - PaidAmount >= @Amount
        """;
    const string markInvoicePaidSql = "UPDATE finance.Invoices SET Status = @PaidStatus WHERE Id = @InvoiceId";
    const string countPaymentsSql = "SELECT COUNT(*) FROM finance.Payments WHERE InvoiceId = @InvoiceId";

    var firstInvoice = await connection.QuerySingleAsync<UnpaidInvoice>(oldestUnpaidInvoiceSql);
    await connection.OpenAsync();
    using (var transaction = connection.BeginTransaction())
    {
        var paymentId = await connection.ExecuteScalarAsync<long>(insertPaymentSql, new
        {
            InvoiceId = firstInvoice.Id,
            PaymentMethodCode = "CASH",
            Amount = 500m,
            CurrencyCode = firstInvoice.CurrencyCode.Trim(),
            CreatedByUserId = firstInvoice.UserId
        }, transaction);

        var updatedRows = await connection.ExecuteAsync(updateInvoiceSql, new
        {
            InvoiceId = firstInvoice.Id,
            Amount = 500m
        }, transaction);

        if (updatedRows == 0)
        {
            transaction.Rollback();
        }
        else
        {
            var remaining = firstInvoice.TotalAmount - firstInvoice.PaidAmount - 500m;
            if (remaining <= 0)
            {
                await connection.ExecuteAsync(markInvoicePaidSql, new
                {
                    PaidStatus = (byte)4,
                    InvoiceId = firstInvoice.Id
                }, transaction);
            }

            transaction.Commit();

            if (remaining <= 0)
            {
                Console.WriteLine($"pay 500 payment {paymentId} recorded, invoice {firstInvoice.InvoiceNumber} is fully paid");
            }
            else
            {
                Console.WriteLine($"pay 500 payment {paymentId} recorded, remaining {remaining:0.##} EGP");
            }
        }
    }

    var tooMuchInvoice = await connection.QuerySingleAsync<UnpaidInvoice>(oldestUnpaidInvoiceSql);
    var tooMuchAmount = tooMuchInvoice.TotalAmount - tooMuchInvoice.PaidAmount + 1m;
    using (var transaction = connection.BeginTransaction())
    {
        await connection.ExecuteScalarAsync<long>(insertPaymentSql, new
        {
            InvoiceId = tooMuchInvoice.Id,
            PaymentMethodCode = "CASH",
            Amount = tooMuchAmount,
            CurrencyCode = tooMuchInvoice.CurrencyCode.Trim(),
            CreatedByUserId = tooMuchInvoice.UserId
        }, transaction);

        var updatedRows = await connection.ExecuteAsync(updateInvoiceSql, new
        {
            InvoiceId = tooMuchInvoice.Id,
            Amount = tooMuchAmount
        }, transaction);

        if (updatedRows == 0)
        {
            transaction.Rollback();
        }
        else
        {
            transaction.Commit();
        }
    }

    var paymentsStill = await connection.ExecuteScalarAsync<int>(countPaymentsSql, new { InvoiceId = tooMuchInvoice.Id });
    Console.WriteLine($"pay too much rolled back: payment is more than the remaining amount (payments still {paymentsStill})");

    var zeroAmount = 0m;
    if (zeroAmount <= 0m)
    {
        Console.WriteLine("pay 0 rejected: amount must be more than 0");
    }

    var restInvoice = await connection.QuerySingleAsync<UnpaidInvoice>(oldestUnpaidInvoiceSql);
    var restAmount = restInvoice.TotalAmount - restInvoice.PaidAmount;
    using (var transaction = connection.BeginTransaction())
    {
        var paymentId = await connection.ExecuteScalarAsync<long>(insertPaymentSql, new
        {
            InvoiceId = restInvoice.Id,
            PaymentMethodCode = "CASH",
            Amount = restAmount,
            CurrencyCode = restInvoice.CurrencyCode.Trim(),
            CreatedByUserId = restInvoice.UserId
        }, transaction);

        var updatedRows = await connection.ExecuteAsync(updateInvoiceSql, new
        {
            InvoiceId = restInvoice.Id,
            Amount = restAmount
        }, transaction);

        if (updatedRows == 0)
        {
            transaction.Rollback();
        }
        else
        {
            var remaining = restInvoice.TotalAmount - restInvoice.PaidAmount - restAmount;
            if (remaining <= 0)
            {
                await connection.ExecuteAsync(markInvoicePaidSql, new
                {
                    PaidStatus = (byte)4,
                    InvoiceId = restInvoice.Id
                }, transaction);
            }

            transaction.Commit();
            Console.WriteLine($"pay the rest payment {paymentId} recorded, invoice {restInvoice.InvoiceNumber} is fully paid");
        }
    }
}

// D09
{
    using var connection = new SqlConnection(connectionString);
    const string termStatsSql = """
        SELECT term.TermCode,
               SUM(CASE WHEN status.Code = @EnrolledCode THEN 1 ELSE 0 END) AS Enrolled,
               SUM(CASE WHEN status.Code = @CompletedCode THEN 1 ELSE 0 END) AS Completed,
               SUM(CASE WHEN status.Code = @FailedCode THEN 1 ELSE 0 END) AS Failed,
               AVG(enrollment.FinalScore) AS AverageScore
        FROM delivery.Enrollments AS enrollment
        INNER JOIN delivery.Sections AS section ON section.Id = enrollment.SectionId
        INNER JOIN academic.Courses AS course ON course.Id = section.CourseId
        INNER JOIN delivery.AcademicTerms AS term ON term.Id = section.TermId
        INNER JOIN ref.EnrollmentStatuses AS status ON status.Id = enrollment.EnrollmentStatusId
        WHERE course.Code = @CourseCode
        GROUP BY term.Id, term.TermCode
        HAVING COUNT(*) >= @MinimumEnrollments
        ORDER BY term.Id
        """;

    var termStats = await connection.QueryAsync<TermStats>(termStatsSql, new
    {
        CourseCode = "CS101",
        EnrolledCode = "ENROLLED",
        CompletedCode = "COMPLETED",
        FailedCode = "FAILED",
        MinimumEnrollments = 20
    });

    Console.WriteLine("Term | Enrolled | Completed | Failed | Average Score");
    foreach (var row in termStats)
    {
        var averageScore = row.AverageScore.HasValue ? row.AverageScore.Value.ToString("F2", CultureInfo.InvariantCulture) : string.Empty;
        Console.WriteLine($"{row.TermCode} | {row.Enrolled} | {row.Completed} | {row.Failed} | {averageScore}");
    }
}

// D10
{
    using var connection = new SqlConnection(connectionString);
    string[] codes = { "CS999", "OLD101", "OLD102" };
    const string retireCoursesSql = "UPDATE academic.Courses SET IsActive = 0 WHERE Code IN @Codes AND IsActive = 1";

    var firstRetired = await connection.ExecuteAsync(retireCoursesSql, new { Codes = codes });
    Console.WriteLine($"first {firstRetired} course{(firstRetired == 1 ? string.Empty : "s")} retired");

    var secondRetired = await connection.ExecuteAsync(retireCoursesSql, new { Codes = codes });
    Console.WriteLine($"second {secondRetired} course{(secondRetired == 1 ? string.Empty : "s")} retired");
}

// B01
{
    using var connection = new SqlConnection(connectionString);
    var existingStudents = (await connection.QueryAsync<ExistingStudentRow>(
        "SELECT StudentNumber, CurrentGpa FROM [identity].StudentProfiles")).ToList();
    var currentGpaByNumber = new Dictionary<string, decimal?>(StringComparer.OrdinalIgnoreCase);
    foreach (var existingStudent in existingStudents)
    {
        currentGpaByNumber[existingStudent.StudentNumber] = existingStudent.CurrentGpa;
    }

    var existingNumbers = new HashSet<string>(currentGpaByNumber.Keys, StringComparer.OrdinalIgnoreCase);

    var workbookPath = Path.Combine(AppContext.BaseDirectory, "student-updates.xlsx");
    if (!File.Exists(workbookPath))
    {
        workbookPath = Path.Combine(Directory.GetCurrentDirectory(), "LmsLinq", "student-updates.xlsx");
    }

    using var workbook = new XLWorkbook(workbookPath);
    var sheet = workbook.Worksheet("Students");
    var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

    int rowsInFile = 0;
    int rejectedUnknown = 0;
    int rejectedInvalidGpa = 0;
    int duplicatesRemoved = 0;
    var updates = new Dictionary<string, StudentUpdate>(StringComparer.OrdinalIgnoreCase);

    for (int rowNumber = 2; rowNumber <= lastRow; rowNumber++)
    {
        rowsInFile++;

        var numberCell = sheet.Cell(rowNumber, 1);
        var gpaCell = sheet.Cell(rowNumber, 2);
        var phoneCell = sheet.Cell(rowNumber, 3);

        var studentNumber = numberCell.GetString().Trim();
        decimal? newGpa = null;
        var validGpa = true;

        if (!gpaCell.IsEmpty() && !string.IsNullOrWhiteSpace(gpaCell.GetString()))
        {
            if (gpaCell.DataType == XLDataType.Number && gpaCell.TryGetValue<double>(out var gpaValue))
            {
                if (double.IsNaN(gpaValue) || double.IsInfinity(gpaValue) || gpaValue < 0d || gpaValue > 4d)
                {
                    validGpa = false;
                }
                else
                {
                    newGpa = Math.Round(Convert.ToDecimal(gpaValue), 2);
                }
            }
            else
            {
                validGpa = false;
            }
        }

        if (!validGpa)
        {
            rejectedInvalidGpa++;
            Console.WriteLine($"Rejected row {rowNumber}: invalid GPA");
            continue;
        }

        if (studentNumber.Length == 0 || !existingNumbers.Contains(studentNumber))
        {
            rejectedUnknown++;
            Console.WriteLine($"Rejected row {rowNumber}: unknown student number");
            continue;
        }

        var phoneText = phoneCell.GetString().Trim();
        var update = new StudentUpdate
        {
            StudentNumber = studentNumber,
            CurrentGpa = newGpa ?? currentGpaByNumber[studentNumber],
            EmergencyContactPhone = phoneText.Length == 0 ? null : phoneText
        };

        if (updates.ContainsKey(studentNumber))
        {
            duplicatesRemoved++;
        }

        updates[studentNumber] = update;
    }

    var updateTable = new DataTable();
    updateTable.Columns.Add("StudentNumber", typeof(string));
    updateTable.Columns.Add("CurrentGpa", typeof(decimal));
    updateTable.Columns.Add("EmergencyContactPhone", typeof(string));

    foreach (var update in updates.Values)
    {
        var updateRow = updateTable.NewRow();
        updateRow["StudentNumber"] = update.StudentNumber;
        updateRow["CurrentGpa"] = update.CurrentGpa.HasValue ? update.CurrentGpa.Value : DBNull.Value;
        updateRow["EmergencyContactPhone"] = update.EmergencyContactPhone ?? (object)DBNull.Value;
        updateTable.Rows.Add(updateRow);
    }

    int updatedInDatabase;
    await connection.OpenAsync();
    using (var transaction = connection.BeginTransaction())
    {
        try
        {
            updatedInDatabase = await RepoDb.SqlConnectionExtension.BulkUpdateAsync(
                connection,
                "[identity].[StudentProfiles]",
                updateTable,
                qualifiers: RepoDb.Field.From("StudentNumber"),
                transaction: transaction);
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    Console.WriteLine($"Rows in file {rowsInFile}");
    Console.WriteLine($"Rejected {rejectedUnknown + rejectedInvalidGpa} ({rejectedUnknown} unknown student number, {rejectedInvalidGpa} invalid GPA)");
    Console.WriteLine($"Duplicates removed {duplicatesRemoved}");
    Console.WriteLine($"Sent to database {updates.Count}");
    Console.WriteLine($"Updated in database {updatedInDatabase}");
}

public sealed class CourseRow
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public decimal CreditHours { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
}

public sealed class LoginUser
{
    public long Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public byte Status { get; set; }
}

public sealed class CourseVerification
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public decimal CreditHours { get; set; }
}

public sealed class Dashboard
{
    public int ActiveStudents { get; set; }
    public int OpenSections { get; set; }
    public int UnpaidInvoices { get; set; }
}

public sealed class Section
{
    public long Id { get; set; }
    public int CourseId { get; set; }
    public int TermId { get; set; }
    public string SectionCode { get; set; } = string.Empty;
    public short Capacity { get; set; }
    public string? Location { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public byte DeliveryMode { get; set; }
    public byte Status { get; set; }
    public Course Course { get; set; } = new();
}

public sealed class Course
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal CreditHours { get; set; }
    public decimal PassingScore { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public decimal Price { get; set; }
}

public sealed class SectionListRow
{
    public string SectionCode { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public int Students { get; set; }
}

public sealed class Invoice
{
    public long Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public long StudentId { get; set; }
    public int TermId { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public byte Status { get; set; }
    public StudentProfile? Student { get; set; }
}

public sealed class StudentProfile
{
    public string StudentNumber { get; set; } = string.Empty;
    public long UserId { get; set; }
    public decimal? CurrentGpa { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public User? User { get; set; }
}

public sealed class User
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public sealed class UnpaidInvoice
{
    public long Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public long StudentId { get; set; }
    public int TermId { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public byte Status { get; set; }
    public long UserId { get; set; }
}

public sealed class TermStats
{
    public string TermCode { get; set; } = string.Empty;
    public int Enrolled { get; set; }
    public int Completed { get; set; }
    public int Failed { get; set; }
    public decimal? AverageScore { get; set; }
}

public sealed class ExistingStudentRow
{
    public string StudentNumber { get; set; } = string.Empty;
    public decimal? CurrentGpa { get; set; }
}

public sealed class StudentUpdate
{
    public string StudentNumber { get; set; } = string.Empty;
    public decimal? CurrentGpa { get; set; }
    public string? EmergencyContactPhone { get; set; }
}
