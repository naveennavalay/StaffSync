using System;
using System.Linq;
using System.Configuration;
using System.Collections.Generic;
using System.Web.Http;
using DALStaffSync;
using ModelStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Read-only dashboard API for birthday, work anniversary, leave and joining highlights.
    /// Employee ID is supplied by the trusted WebStaffSync server.
    /// </summary>
    [RoutePrefix("api/employee-dashboard-highlights")]
    public sealed class EmployeeDashboardHighlightsController : ApiController
    {
        private const string ApiKeyHeader = "X-StaffSync-Profile-Key";
        private readonly clsDashboardPeopleHighlights _dal = new clsDashboardPeopleHighlights();

        [HttpGet]
        [Route("{employeeId:int}")]
        public IHttpActionResult Get(int employeeId)
        {
            if (employeeId <= 0)
                return BadRequest("A valid employee identity is required.");

            if (!IsTrustedWebStaffSyncRequest())
                return Unauthorized();

            try
            {
                int clientId = _dal.GetClientIdForEmployee(employeeId);
                if (clientId <= 0)
                    return NotFound();

                DateTime today = DateTime.Today;
                List<DashboardPeopleEmployee> employees =
                    _dal.GetEmployees(clientId) ?? new List<DashboardPeopleEmployee>();
                var leaveToday = _dal.GetApprovedLeaveToday(clientId, today);

                var birthdayToday = employees
                    .Where(x => x.DOB.HasValue && IsObservedToday(x.DOB.Value, today))
                    .Select(x => new
                    {
                        x.EmpID,
                        x.EmpCode,
                        x.EmpName,
                        x.DepartmentTitle,
                        x.DesignationTitle,
                        DOB = x.DOB
                    })
                    .ToList();

                var upcomingBirthdays = employees
                    .Where(x => x.DOB.HasValue)
                    .Select(x => new { Employee = x, Date = NextOccurrence(x.DOB.Value, today) })
                    .Where(x => x.Date > today && x.Date <= today.AddDays(30))
                    .OrderBy(x => x.Date)
                    .Select(x => new
                    {
                        x.Employee.EmpID,
                        x.Employee.EmpCode,
                        x.Employee.EmpName,
                        x.Employee.DepartmentTitle,
                        x.Employee.DesignationTitle,
                        nextDate = x.Date
                    })
                    .ToList();

                var workAnniversaryToday = employees
                    .Where(x => x.DOJ.HasValue && x.DOJ.Value.Date < today &&
                                IsObservedToday(x.DOJ.Value, today))
                    .Select(x => new
                    {
                        x.EmpID,
                        x.EmpCode,
                        x.EmpName,
                        x.DepartmentTitle,
                        x.DesignationTitle,
                        DOJ = x.DOJ,
                        yearsCompleted = today.Year - x.DOJ.Value.Year
                    })
                    .ToList();

                var upcomingWorkAnniversaries = employees
                    .Where(x => x.DOJ.HasValue && x.DOJ.Value.Date < today)
                    .Select(x => new { Employee = x, Date = NextOccurrence(x.DOJ.Value, today) })
                    .Where(x => x.Date > today && x.Date <= today.AddDays(30))
                    .OrderBy(x => x.Date)
                    .Select(x => new
                    {
                        x.Employee.EmpID,
                        x.Employee.EmpCode,
                        x.Employee.EmpName,
                        x.Employee.DepartmentTitle,
                        x.Employee.DesignationTitle,
                        x.Employee.DOJ,
                        nextDate = x.Date,
                        yearsCompleted = x.Date.Year - x.Employee.DOJ.Value.Year
                    })
                    .ToList();

                var peopleOnLeaveToday = (leaveToday ?? new List<DashboardPeopleLeave>())
                    .Select(x => new
                    {
                        x.EmpID,
                        x.EmpName,
                        x.LeaveTypeTitle,
                        x.ActualLeaveDateFrom,
                        x.ActualLeaveDateTo
                    })
                    .ToList();

                var joinedToday = employees
                    .Where(x => x.DOJ.HasValue && x.DOJ.Value.Date == today)
                    .Select(x => new
                    {
                        x.EmpID,
                        x.EmpCode,
                        x.EmpName,
                        x.DepartmentTitle,
                        x.DesignationTitle,
                        DOJ = x.DOJ
                    })
                    .ToList();

                var recentlyJoined = employees
                    .Where(x => x.DOJ.HasValue && x.DOJ.Value.Date >= today.AddDays(-30) &&
                                x.DOJ.Value.Date < today)
                    .OrderByDescending(x => x.DOJ)
                    .Select(x => new
                    {
                        x.EmpID,
                        x.EmpCode,
                        x.EmpName,
                        x.DepartmentTitle,
                        x.DesignationTitle,
                        DOJ = x.DOJ
                    })
                    .ToList();

                return Ok(new
                {
                    success = true,
                    employeeId = employeeId,
                    birthdayToday = birthdayToday,
                    upcomingBirthdays = upcomingBirthdays,
                    workAnniversaryToday = workAnniversaryToday,
                    upcomingWorkAnniversaries = upcomingWorkAnniversaries,
                    peopleOnLeaveToday = peopleOnLeaveToday,
                    joinedToday = joinedToday,
                    recentlyJoined = recentlyJoined
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Employee dashboard highlights retrieval failed for EmpID {0}: {1}",
                    employeeId, ex);
                return InternalServerError();
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            if (string.IsNullOrWhiteSpace(expected))
                return false;

            IEnumerable<string> suppliedValues;
            if (!Request.Headers.TryGetValues(ApiKeyHeader, out suppliedValues))
                return false;

            string supplied = suppliedValues.FirstOrDefault();
            return !string.IsNullOrWhiteSpace(supplied) && FixedTimeEquals(expected, supplied);
        }

        private static bool FixedTimeEquals(string left, string right)
        {
            if (left == null || right == null || left.Length != right.Length)
                return false;

            int difference = 0;
            for (int i = 0; i < left.Length; i++)
                difference |= left[i] ^ right[i];

            return difference == 0;
        }

        private static bool IsObservedToday(DateTime source, DateTime today)
        {
            if (source.Month == today.Month && source.Day == today.Day)
                return true;

            // Observe 29-Feb birthdays/anniversaries on 28-Feb in non-leap years.
            return source.Month == 2 && source.Day == 29 &&
                   today.Month == 2 && today.Day == 28 && !DateTime.IsLeapYear(today.Year);
        }

        private static DateTime NextOccurrence(DateTime source, DateTime today)
        {
            int month = source.Month;
            int day = source.Day;
            int year = today.Year;

            if (month == 2 && day == 29 && !DateTime.IsLeapYear(year))
                day = 28;

            DateTime candidate = new DateTime(year, month, day);
            if (candidate <= today)
            {
                year++;
                day = source.Day;
                if (month == 2 && day == 29 && !DateTime.IsLeapYear(year))
                    day = 28;
                candidate = new DateTime(year, month, day);
            }

            return candidate;
        }
    }
}
