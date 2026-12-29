using LmsLinq.Data;
using LmsLinq.Models;

var db = LmsDb.CreateSeeded(seed: 42);

// Q01
Console.WriteLine("Q01");
Console.WriteLine("Course Code | Course Title | Credit Hours | Published Modules");
var q01 = db.CourseList
    .Where(course => course.IsActive
        && course.CreditHours >= 3
        && course.Department.Code == "AI"
        && course.Modules.Any(module => module.IsPublished))
    .Select(course => new
    {
        course.Code,
        course.Title,
        course.CreditHours,
        PublishedModules = course.Modules.Count(module => module.IsPublished)
    })
    .OrderByDescending(courseRow => courseRow.CreditHours)
    .ThenBy(courseRow => courseRow.Title)
    .ToList();
foreach (var row in q01)
{
    Console.WriteLine($"{row.Code} | {row.Title} | {row.CreditHours:0.##} | {row.PublishedModules}");
}

Console.WriteLine();
// Q02
Console.WriteLine("Q02");
Console.WriteLine("Instructor | Academic Title | Sections | Different Courses");
var q02 = db.DepartmentList
    .Where(department => department.Code == "CS")
    .SelectMany(department => department.Courses, (department, course) => course)
    .SelectMany(course => course.Sections, (course, section) => new { Course = course, Section = section })
    .Where(item => item.Section.Term.TermCode == "2026-SPRING")
    .SelectMany(item => item.Section.Instructors, (item, assignment) => new { Assignment = assignment, Section = item.Section })
    .GroupBy(item => item.Assignment.Instructor)
    .Select(group => new
    {
        Instructor = group.Key,
        Sections = group.Select(item => item.Section.Id).Distinct().Count(),
        DifferentCourses = group.Select(item => item.Section.CourseId).Distinct().Count()
    })
    .OrderByDescending(item => item.Sections)
    .ThenBy(item => item.Instructor.User.FirstName)
    .ThenBy(item => item.Instructor.User.LastName)
    .ToList();
foreach (var row in q02)
{
    Console.WriteLine($"{row.Instructor.User.FirstName} {row.Instructor.User.LastName} | {row.Instructor.AcademicTitle} | {row.Sections} | {row.DifferentCourses}");
}

Console.WriteLine();
// Q03
Console.WriteLine("Q03");
Console.WriteLine("Term | Department | Graded | Average Score");
var q03 = db.EnrollmentList
    .Where(enrollment => enrollment.FinalScore != null)
    .GroupBy(enrollment => new
    {
        TermId = enrollment.Section.Term.Id,
        TermCode = enrollment.Section.Term.TermCode,
        Department = enrollment.Section.Course.Department.Code
    })
    .Select(group => new
    {
        group.Key.TermId,
        group.Key.TermCode,
        group.Key.Department,
        Graded = group.Count(),
        AverageScore = group.Average(enrollment => enrollment.FinalScore!.Value)
    })
    .Where(item => item.Graded >= 50)
    .OrderBy(item => item.TermId)
    .ThenByDescending(item => item.AverageScore)
    .ToList();
foreach (var row in q03)
{
    Console.WriteLine($"{row.TermCode} | {row.Department} | {row.Graded} | {row.AverageScore:F2}");
}

Console.WriteLine();
// Q04
Console.WriteLine("Q04");
Console.WriteLine("Student Number | Student Name | Invoices | Owed (EGP)");
var studentById = db.StudentList.ToDictionary(student => student.Id);
var q04 = db.InvoiceList
    .AggregateBy(
        invoice => invoice.StudentId,
        (Count: 0, Owed: 0m),
        (total, invoice) => (total.Count + 1, total.Owed + (invoice.TotalAmount - invoice.PaidAmount)))
    .Where(entry => entry.Value.Owed > 15000)
    .Select(entry => new
    {
        Student = studentById[entry.Key],
        entry.Value.Count,
        entry.Value.Owed
    })
    .OrderByDescending(item => item.Owed)
    .ThenBy(item => item.Student.StudentNumber)
    .ToList();
foreach (var row in q04)
{
    Console.WriteLine($"{row.Student.StudentNumber} | {row.Student.User.FirstName} {row.Student.User.LastName} | {row.Count} | {row.Owed:N0}");
}

Console.WriteLine();
// Q05
Console.WriteLine("Q05");
Console.WriteLine("Term | Invoices | Billed (EGP) | Collected (EGP)");
var q05 = db.AcademicTermList
    .LeftJoin(
        db.InvoiceList,
        term => term.Id,
        invoice => invoice.TermId,
        (term, invoice) => new { Term = term, Invoice = invoice })
    .GroupBy(item => item.Term)
    .Select(group => new
    {
        TermId = group.Key.Id,
        group.Key.TermCode,
        Invoices = group.Count(item => item.Invoice != null),
        Billed = group.Sum(item => item.Invoice?.TotalAmount ?? 0m),
        Collected = group.Sum(item => item.Invoice?.PaidAmount ?? 0m)
    })
    .OrderBy(item => item.TermId)
    .ToList();
foreach (var row in q05)
{
    Console.WriteLine($"{row.TermCode} | {row.Invoices} | {row.Billed:N0} | {row.Collected:N0}");
}

Console.WriteLine();
// Q06
Console.WriteLine("Q06");
Console.WriteLine("Student Number | Course Code | Failed In | Passed In | Passing Score");
var failedEnrollments = db.EnrollmentList.Where(enrollment => enrollment.EnrollmentStatus.Code == "FAILED");
var passedEnrollments = db.EnrollmentList.Where(enrollment => enrollment.EnrollmentStatus.Code == "COMPLETED");
var q06 = failedEnrollments
    .Join(
        passedEnrollments,
        failed => new { failed.StudentId, CourseId = failed.Section.CourseId },
        passed => new { passed.StudentId, CourseId = passed.Section.CourseId },
        (failed, passed) => new { Failed = failed, Passed = passed })
    .Where(pair => pair.Passed.Section.Term.StartDate > pair.Failed.Section.Term.StartDate)
    .Select(pair => new
    {
        StudentNumber = pair.Failed.Student.StudentNumber,
        CourseCode = pair.Failed.Section.Course.Code,
        FailedIn = pair.Failed.Section.Term.TermCode,
        PassedIn = pair.Passed.Section.Term.TermCode,
        PassingScore = pair.Passed.FinalScore ?? 0m
    })
    .OrderBy(item => item.StudentNumber)
    .ThenBy(item => item.CourseCode)
    .ThenBy(item => item.FailedIn)
    .ThenBy(item => item.PassedIn)
    .ToList();
foreach (var row in q06)
{
    Console.WriteLine($"{row.StudentNumber} | {row.CourseCode} | {row.FailedIn} | {row.PassedIn} | {row.PassingScore:F2}");
}

Console.WriteLine();
// Q07
Console.WriteLine("Q07");
Console.WriteLine("Recommended Term | Course Code | Course Title");
var targetStudent = db.StudentList.Single(student => student.StudentNumber == "S202000001");
var activeMembership = targetStudent.Memberships.First(membership => membership.IsActive);
var completedCourseIds = targetStudent.Enrollments
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "COMPLETED")
    .Select(enrollment => enrollment.Section.CourseId);
var q07 = activeMembership.Program.ProgramCourses
    .Where(programCourse => programCourse.IsRequired)
    .ExceptBy(completedCourseIds, programCourse => programCourse.CourseId)
    .OrderBy(programCourse => programCourse.RecommendedTerm)
    .ThenBy(programCourse => programCourse.Course.Code)
    .ToList();
foreach (var row in q07)
{
    Console.WriteLine($"{row.RecommendedTerm} | {row.Course.Code} | {row.Course.Title}");
}

Console.WriteLine();
// Q08
Console.WriteLine("Q08");
Console.WriteLine("Section | Role | Email");
var busiestSection = db.SectionList
    .Where(section => section.Term.TermCode == "2026-SPRING")
    .MaxBy(section => section.Enrollments.Count)!;
var instructorContacts = busiestSection.Instructors
    .Select(assignment => new
    {
        Section = busiestSection.SectionCode,
        Role = "Instructor",
        Email = assignment.Instructor.User.Email
    });
var studentContacts = busiestSection.Enrollments
    .Where(enrollment => enrollment.EnrollmentStatus.CountsTowardCapacity)
    .Select(enrollment => new
    {
        Section = busiestSection.SectionCode,
        Role = "Student",
        Email = enrollment.Student.User.Email
    });
var q08 = instructorContacts
    .UnionBy(studentContacts, contact => contact.Email)
    .ToList();
foreach (var row in q08)
{
    Console.WriteLine($"{row.Section} | {row.Role} | {row.Email}");
}

Console.WriteLine();
// Q09
Console.WriteLine("Q09");
Console.WriteLine("Student Number | Enrolled Course | Missing Prerequisite | Minimum Grade");
var passedLookup = db.EnrollmentList
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "COMPLETED" && enrollment.FinalScore != null)
    .ToLookup(enrollment => (enrollment.StudentId, enrollment.Section.CourseId));
var q09 = db.EnrollmentList
    .Where(enrollment => enrollment.Section.Term.TermCode == "2026-SPRING"
        && enrollment.Section.Course.Department.Code == "CS"
        && enrollment.EnrollmentStatus.Code == "ENROLLED")
    .SelectMany(
        enrollment => enrollment.Section.Course.Prerequisites,
        (enrollment, prerequisite) => new { Enrollment = enrollment, Prerequisite = prerequisite })
    .Where(item => !passedLookup[(item.Enrollment.StudentId, item.Prerequisite.PrerequisiteCourseId)]
        .Any(passed => passed.FinalScore >= item.Prerequisite.MinimumGradePercent))
    .Select(item => new
    {
        StudentNumber = item.Enrollment.Student.StudentNumber,
        EnrolledCourse = item.Enrollment.Section.Course.Code,
        MissingPrerequisite = item.Prerequisite.PrerequisiteCourse.Code,
        MinimumGrade = item.Prerequisite.MinimumGradePercent
    })
    .OrderBy(item => item.EnrolledCourse)
    .ThenBy(item => item.StudentNumber)
    .ThenBy(item => item.MissingPrerequisite)
    .ToList();
foreach (var row in q09)
{
    Console.WriteLine($"{row.StudentNumber} | {row.EnrolledCourse} | {row.MissingPrerequisite} | {row.MinimumGrade:0.##}");
}

Console.WriteLine();
// Q10
Console.WriteLine("Q10");
Console.WriteLine("Section | Course Code | Capacity | Enrolled | Over By");
var currentTerm = db.AcademicTermList.Single(term => term.TermCode == "2026-SPRING");
var sectionDictionary = currentTerm.Sections.ToDictionary(section => section.Id);
var q10 = db.EnrollmentList
    .Where(enrollment => enrollment.Section.TermId == currentTerm.Id
        && enrollment.EnrollmentStatus.CountsTowardCapacity)
    .GroupBy(enrollment => enrollment.SectionId)
    .Select(group => new
    {
        Section = sectionDictionary[group.Key],
        Enrolled = group.Count()
    })
    .Where(item => item.Enrolled > item.Section.Capacity)
    .Select(item => new
    {
        item.Section.SectionCode,
        CourseCode = item.Section.Course.Code,
        item.Section.Capacity,
        item.Enrolled,
        OverBy = item.Enrolled - item.Section.Capacity
    })
    .OrderByDescending(item => item.OverBy)
    .ThenBy(item => item.SectionCode)
    .ToList();
foreach (var row in q10)
{
    Console.WriteLine($"{row.SectionCode} | {row.CourseCode} | {row.Capacity} | {row.Enrolled} | {row.OverBy}");
}

Console.WriteLine();
// Q11
Console.WriteLine("Q11");
Console.WriteLine("Grade | Students | Percent");
var q11Counts = db.EnrollmentList
    .Where(enrollment => enrollment.Section.Term.TermCode == "2025-SPRING"
        && enrollment.Section.Course.Department.Code == "CS"
        && enrollment.FinalGrade != null)
    .CountBy(enrollment => enrollment.FinalGrade!)
    .OrderBy(item => item.Key)
    .ToList();
var totalGrades = q11Counts.Sum(item => item.Value);
foreach (var row in q11Counts)
{
    var percent = 100m * row.Value / totalGrades;
    Console.WriteLine($"{row.Key} | {row.Value} | {percent:F1}%");
}

Console.WriteLine();
// Q12
Console.WriteLine("Q12");
Console.WriteLine("Program Code | Study Path");
var q12 = db.ProgramList
    .Where(program => program.IsActive)
    .Select(program => new
    {
        program.Code,
        StudyPath = program.ProgramCourses
            .Where(programCourse => programCourse.IsRequired)
            .OrderBy(programCourse => programCourse.RecommendedTerm)
            .ThenBy(programCourse => programCourse.CourseId)
            .Take(5)
            .Select(programCourse => programCourse.Course.Code)
            .Aggregate((firstCourse, nextCourse) => firstCourse + " → " + nextCourse)
    })
    .OrderBy(item => item.Code)
    .ToList();
foreach (var row in q12)
{
    Console.WriteLine($"{row.Code} | {row.StudyPath}");
}

Console.WriteLine();
// Q13
Console.WriteLine("Q13");
Console.WriteLine("Course Code | Busiest Section | Students | Quietest Section | Students");
var q13 = db.CourseList
    .Where(course => course.Department.Code == "CS")
    .Select(course => new
    {
        Course = course,
        Sections = course.Sections
            .Where(section => section.Term.TermCode == "2026-SPRING")
            .Select(section => new
            {
                section.SectionCode,
                Students = section.Enrollments.Count
            })
            .ToList()
    })
    .Where(item => item.Sections.Count > 1)
    .Select(item => new
    {
        item.Course.Code,
        Busiest = item.Sections.MaxBy(section => section.Students)!,
        Quietest = item.Sections.MinBy(section => section.Students)!
    })
    .OrderBy(item => item.Code)
    .ToList();
foreach (var row in q13)
{
    Console.WriteLine($"{row.Code} | {row.Busiest.SectionCode} | {row.Busiest.Students} | {row.Quietest.SectionCode} | {row.Quietest.Students}");
}

Console.WriteLine();
// Q14
Console.WriteLine("Q14");
Console.WriteLine("Hall | Seats Used | First Student | Last Student");
var q14 = db.EnrollmentList
    .Where(enrollment => enrollment.Section.Term.TermCode == "2026-SPRING"
        && enrollment.Section.Course.Code == "CS101"
        && enrollment.EnrollmentStatus.CountsTowardCapacity)
    .OrderBy(enrollment => enrollment.Student.User.LastName)
    .ThenBy(enrollment => enrollment.Student.User.FirstName)
    .ThenBy(enrollment => enrollment.Student.StudentNumber)
    .Select(enrollment => enrollment.Student)
    .Chunk(40)
    .Select((chunk, index) => new
    {
        Hall = index + 1,
        SeatsUsed = chunk.Length,
        FirstStudent = chunk.First().StudentNumber,
        LastStudent = chunk.Last().StudentNumber
    })
    .ToList();
foreach (var row in q14)
{
    Console.WriteLine($"Hall {row.Hall} | {row.SeatsUsed} | {row.FirstStudent} | {row.LastStudent}");
}

Console.WriteLine();
// Q15
Console.WriteLine("Q15");
Console.WriteLine("Rank | Student Number | Student Name | GPA");
var rankedStudents = db.StudentList
    .Where(student => student.CurrentGpa != null)
    .OrderByDescending(student => student.CurrentGpa)
    .ThenBy(student => student.StudentNumber)
    .Index()
    .Select(entry => new
    {
        Rank = entry.Index + 1,
        Student = entry.Item
    })
    .ToList();
foreach (var row in rankedStudents.Skip(20).Take(10))
{
    Console.WriteLine($"{row.Rank} | {row.Student.StudentNumber} | {row.Student.User.FirstName} {row.Student.User.LastName} | {row.Student.CurrentGpa:F2}");
}
var rankHundred = rankedStudents.ElementAtOrDefault(99);
if (rankHundred != null)
{
    Console.WriteLine($"{rankHundred.Rank} | {rankHundred.Student.StudentNumber} | {rankHundred.Student.User.FirstName} {rankHundred.Student.User.LastName} | {rankHundred.Student.CurrentGpa:F2}");
}

Console.WriteLine();
// Q16
Console.WriteLine("Q16");
Console.WriteLine("Course Code | Term | Average Score | Change");
var mostGradedCourseId = db.EnrollmentList
    .Where(enrollment => enrollment.FinalScore != null)
    .GroupBy(enrollment => enrollment.Section.CourseId)
    .OrderByDescending(group => group.Count())
    .First()
    .Key;
var mostGradedCourse = db.CourseList.Single(course => course.Id == mostGradedCourseId);
var courseTermAverages = db.EnrollmentList
    .Where(enrollment => enrollment.Section.CourseId == mostGradedCourseId && enrollment.FinalScore != null)
    .GroupBy(enrollment => new { enrollment.Section.Term.Id, enrollment.Section.Term.TermCode })
    .Select(group => new
    {
        group.Key.Id,
        group.Key.TermCode,
        AverageScore = group.Average(enrollment => enrollment.FinalScore!.Value)
    })
    .OrderBy(item => item.Id)
    .ToList();
var recentAverages = courseTermAverages.TakeLast(5).ToList();
var q16 = recentAverages
    .Skip(1)
    .Zip(
        recentAverages.SkipLast(1),
        (current, previous) => new { Current = current, Change = current.AverageScore - previous.AverageScore })
    .Select(item => new
    {
        mostGradedCourse.Code,
        item.Current.TermCode,
        item.Current.AverageScore,
        item.Change
    })
    .ToList();
foreach (var row in q16)
{
    var changeText = row.Change >= 0 ? $"+{row.Change:F2}" : $"{row.Change:F2}";
    Console.WriteLine($"{row.Code} | {row.TermCode} | {row.AverageScore:F2} | {changeText}");
}

Console.WriteLine();
// Q17
Console.WriteLine("Q17");
Console.WriteLine("Student Number | Student Name | Open Invoices | Remaining (EGP)");
var walletStudentIds = db.PaymentList
    .Where(payment => payment.PaymentMethod.Code == "WALLET")
    .Select(payment => payment.Invoice.StudentId)
    .ToHashSet();
var q17 = db.InvoiceList
    .Where(invoice => walletStudentIds.Contains(invoice.StudentId) && invoice.TotalAmount > invoice.PaidAmount)
    .GroupBy(invoice => invoice.StudentId)
    .Select(group => new
    {
        Student = studentById[group.Key],
        OpenInvoices = group.Count(),
        Remaining = group.Sum(invoice => invoice.TotalAmount - invoice.PaidAmount)
    })
    .OrderByDescending(item => item.Remaining)
    .ThenBy(item => item.Student.StudentNumber)
    .ToList();
foreach (var row in q17)
{
    Console.WriteLine($"{row.Student.StudentNumber} | {row.Student.User.FirstName} {row.Student.User.LastName} | {row.OpenInvoices} | {row.Remaining:N0}");
}

Console.WriteLine();
// Q18
Console.WriteLine("Q18");
Console.WriteLine("Student Number | Course Code | Status | Enrolled On");
var q18 = db.EnrollmentList
    .OrderByDescending(enrollment => enrollment.EnrolledAtUtc)
    .ThenByDescending(enrollment => enrollment.Id)
    .DistinctBy(enrollment => enrollment.StudentId)
    .Where(enrollment => enrollment.EnrollmentStatus.Code is "DROPPED" or "WITHDRAWN")
    .OrderBy(enrollment => enrollment.Student.StudentNumber)
    .Select(enrollment => new
    {
        enrollment.Student.StudentNumber,
        CourseCode = enrollment.Section.Course.Code,
        Status = enrollment.EnrollmentStatus.Name,
        EnrolledOn = enrollment.EnrolledAtUtc.ToString("yyyy-MM-dd")
    })
    .ToList();
foreach (var row in q18)
{
    Console.WriteLine($"{row.StudentNumber} | {row.CourseCode} | {row.Status} | {row.EnrolledOn}");
}

Console.WriteLine();
// Q19
Console.WriteLine("Q19");
Console.WriteLine("Question Id | Prompt (first 30 chars) | Answers | Correct");
var questionById = db.QuestionList.ToDictionary(question => question.Id);
var q19 = db.AttemptAnswerList
    .Where(answer => answer.SelectedChoiceId != null)
    .GroupBy(answer => answer.QuestionId)
    .Select(group => new
    {
        QuestionId = group.Key,
        Answers = group.Count(),
        Correct = group.Count(answer => answer.SelectedChoice!.IsCorrect)
    })
    .Where(item => item.Answers >= 50)
    .Select(item => new
    {
        item.QuestionId,
        Prompt = questionById[item.QuestionId].Prompt,
        item.Answers,
        Percent = 100m * item.Correct / item.Answers
    })
    .OrderBy(item => item.Percent)
    .ThenBy(item => item.QuestionId)
    .Take(10)
    .ToList();
foreach (var row in q19)
{
    var prompt = row.Prompt.Length > 30 ? row.Prompt[..30] + "…" : row.Prompt;
    Console.WriteLine($"{row.QuestionId} | {prompt} | {row.Answers} | {row.Percent:F1}%");
}

Console.WriteLine();
// Q20
Console.WriteLine("Q20");
Console.WriteLine("Program Code | Student Number | Student Name | First-Term Courses");
var q20 = db.ProgramList
    .Where(program => program.IsActive)
    .SelectMany(
        program => program.Memberships.Where(membership => membership.IsActive),
        (program, membership) => new { Program = program, Membership = membership })
    .Where(item =>
    {
        var firstTermCourses = item.Program.ProgramCourses
            .Where(programCourse => programCourse.IsRequired && programCourse.RecommendedTerm == 1)
            .ToList();
        return firstTermCourses.Count > 0
            && firstTermCourses.All(programCourse => item.Membership.Student.Enrollments.Any(enrollment =>
                enrollment.Section.CourseId == programCourse.CourseId
                && enrollment.EnrollmentStatus.Code == "COMPLETED"
                && enrollment.FinalScore >= programCourse.Course.PassingScore));
    })
    .Select(item => new
    {
        item.Program.Code,
        item.Membership.Student.StudentNumber,
        StudentName = item.Membership.Student.User.FirstName + " " + item.Membership.Student.User.LastName,
        FirstTermCourses = item.Program.ProgramCourses.Count(programCourse => programCourse.IsRequired && programCourse.RecommendedTerm == 1)
    })
    .OrderBy(item => item.Code)
    .ThenBy(item => item.StudentNumber)
    .ToList();
foreach (var row in q20)
{
    Console.WriteLine($"{row.Code} | {row.StudentNumber} | {row.StudentName} | {row.FirstTermCourses}");
}
