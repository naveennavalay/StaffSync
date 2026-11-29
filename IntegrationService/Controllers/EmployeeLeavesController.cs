using System;
using System.Linq;
using System.Net;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Read-only employee self-service leave information.
    /// Employee ID is supplied by the trusted WebStaffSync server.
    /// </summary>
    [RoutePrefix("api/employee-leaves")]
    public sealed class EmployeeLeavesController : ApiController
    {
        private const string ApiKeyHeader = "X-StaffSync-Profile-Key";

        [HttpGet]
        [Route("{employeeId:int}")]
        public IHttpActionResult GetEmployeeLeaves(int employeeId)
        {
            if (employeeId <= 0)
                return BadRequest("A valid employee identity is required.");

            if (!IsTrustedWebStaffSyncRequest())
                return Unauthorized();

            try
            {
                var leaveTR = new clsLeaveTRList();
                var entitlementDAL = new clsEmpLeaveEntitlementInfo();

                int leaveMasId = leaveTR.getMaxLeaveMasID(employeeId);
                var entitlements = leaveMasId > 0
                    ? entitlementDAL.getEmployeeLeaveEntitilementList(employeeId, leaveMasId)
                    : new System.Collections.Generic.List<ModelStaffSync.LeaveEntitlementInfo>();

                var history = leaveTR.getEmployeeLeaveTRList(employeeId)
                    ?? new System.Collections.Generic.List<ModelStaffSync.EmployeeLeaveTRList>();

                var entitlementRows = (entitlements ?? new System.Collections.Generic.List<ModelStaffSync.LeaveEntitlementInfo>())
                    .Select(x => new
                    {
                        leaveTypeId = x.LeaveTypeID,
                        leaveType = x.LeaveTypeTitle,
                        isPaid = leaveTR.IsLeavePaidOrNot(x.LeaveTypeID),
                        totalLeaves = x.TotalLeaves,
                        usedLeaves = x.UsedLeaves,
                        balanceLeaves = x.BalanceLeaves
                    }).ToList();

                decimal totalAllotted = entitlementRows.Sum(x => Convert.ToDecimal(x.totalLeaves));
                decimal totalUsed = entitlementRows.Sum(x => Convert.ToDecimal(x.usedLeaves));
                decimal totalBalance = entitlementRows.Sum(x => Convert.ToDecimal(x.balanceLeaves));

                var historyRows = history.Select(x => new
                {
                    leaveTransactionId = x.LeaveTRID,
                    leaveType = x.LeaveTypeTitle,
                    leaveFrom = x.ActualLeaveDateFrom,
                    leaveTo = x.ActualLeaveDateTo,
                    leaveDuration = x.LeaveDuration,
                    comments = x.LeaveComments,
                    status = GetDesktopStatus(x.LeaveApprovalComments, x.LeaveRejectionComments, x.Canceled),
                    approvalComments = x.LeaveApprovalComments,
                    rejectionComments = x.LeaveRejectionComments,
                    canceled = x.Canceled
                }).ToList();

                return Ok(new
                {
                    success = true,
                    employeeId = employeeId,
                    leaveMasId = leaveMasId,
                    availableLeave = leaveTR.getBalanceLeave(employeeId),
                    summary = new
                    {
                        totalAllotted = totalAllotted,
                        totalUsed = totalUsed,
                        totalBalance = totalBalance
                    },
                    entitlements = entitlementRows,
                    history = historyRows
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Employee leave retrieval failed for EmpID {0}: {1}", employeeId, ex);
                return InternalServerError();
            }
        }

        [HttpPost]
        [Route("{employeeId:int}/request")]
        public IHttpActionResult RequestLeave(int employeeId, LeaveRequestDto input)
        {
            if (employeeId <= 0 || input == null || input.LeaveTypeId <= 0)
                return BadRequest("Please provide valid leave details.");
            if (!IsTrustedWebStaffSyncRequest())
                return Unauthorized();

            DateTime fromDate, toDate;
            if (!DateTime.TryParseExact(input.LeaveFrom, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out fromDate) ||
                !DateTime.TryParseExact(input.LeaveTo, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out toDate) || toDate.Date < fromDate.Date)
                return BadRequest("Enter valid From and To dates.");

            var mode = (input.LeaveMode ?? string.Empty).Trim();
            if (mode != "Full Day" && mode != "First Half" && mode != "Second Half")
                return BadRequest("Select a valid leave duration.");
            if (!input.AllowBackDated && fromDate.Date < DateTime.Today)
                return Content(HttpStatusCode.BadRequest, new { success = false, message = "Past leave dates require Allow Back Dated." });

            try
            {
                var leaveDal = new clsLeaveTRList();
                int leaveMasId = leaveDal.getMaxLeaveMasID(employeeId);
                if (leaveMasId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Leave entitlement is not configured for this employee." });

                var entitlementDal = new clsEmpLeaveEntitlementInfo();
                var entitlements = entitlementDal.getEmployeeLeaveEntitilementList(employeeId, leaveMasId);
                var entitlement = entitlements == null ? null : entitlements.FirstOrDefault(x => x.LeaveTypeID == input.LeaveTypeId);
                if (entitlement == null)
                    return Content(HttpStatusCode.BadRequest, new { success = false, message = "The selected leave type is not assigned to this employee." });

                bool isPaid = leaveDal.IsLeavePaidOrNot(input.LeaveTypeId);
                decimal calendarDays = Convert.ToDecimal((toDate.Date - fromDate.Date).TotalDays + 1);
                decimal requestedDays = mode == "Full Day" ? calendarDays : calendarDays / 2m;
                decimal currentBalance = leaveDal.getSpecificLeaveTypeBalance(leaveMasId, input.LeaveTypeId);
                if (isPaid && requestedDays > currentBalance)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Insufficient balance for the selected leave type." });

                // Match desktop duplicate detection for every requested date.
                for (DateTime day = fromDate.Date; day <= toDate.Date; day = day.AddDays(1))
                {
                    if (leaveDal.AttendanceExistsForToday(employeeId, day, input.LeaveTypeId, mode))
                        return Content(HttpStatusCode.Conflict, new { success = false, message = "A leave entry already exists for " + day.ToString("dd-MMM-yyyy") + "." });
                }

                string approval = isPaid ? "Not yet Approved" : "Approved : Approved";
                string rejection = isPaid ? "Not yet Rejected" : "Not Rejected";
                string note = (input.LeaveNote ?? string.Empty).Trim();
                if (note.Length > 500) note = note.Substring(0, 500);
                if (string.IsNullOrWhiteSpace(note)) note = "Leave Request";

                int lastTransactionId = 0;
                if (mode == "Full Day")
                {
                    // Desktop creates one transaction row for each full day.
                    for (DateTime day = fromDate.Date; day <= toDate.Date; day = day.AddDays(1))
                    {
                        lastTransactionId = leaveDal.InsertLeaveTransaction(
                            employeeId, input.LeaveTypeId, DateTime.Now, note, day, day, 1m,
                            mode, DateTime.Now, approval, DateTime.Now, rejection, employeeId);
                        if (lastTransactionId <= 0)
                            return Content(HttpStatusCode.InternalServerError, new { success = false, message = "The leave request could not be completely saved. Please contact your administrator to verify the leave register before retrying." });
                    }
                }
                else
                {
                    // Desktop stores a half-day range as one transaction at 0.5 per calendar day.
                    lastTransactionId = leaveDal.InsertLeaveTransaction(
                        employeeId, input.LeaveTypeId, DateTime.Now, note, fromDate, toDate, requestedDays,
                        mode, DateTime.Now, approval, DateTime.Now, rejection, employeeId);
                    if (lastTransactionId <= 0)
                        return Content(HttpStatusCode.InternalServerError, new { success = false, message = "The leave request could not be saved." });
                }

                if (isPaid)
                {
                    int balanceUpdate = leaveDal.UpdateSpecificLeaveTypeBalance(
                        leaveMasId, input.LeaveTypeId, currentBalance - requestedDays);
                    if (balanceUpdate <= 0)
                        return Content(HttpStatusCode.InternalServerError, new { success = false, message = "The leave transaction was saved, but the leave balance update failed. Please contact your administrator." });
                }
                else
                {
                    // Match the desktop LOP attendance annotation behavior.
                    var attendanceDal = new clsAttendanceMas();
                    for (DateTime day = fromDate.Date; day <= toDate.Date; day = day.AddDays(1))
                    {
                        var attendance = attendanceDal.GetEmployeeSpecificDailyAttendanceInfo(employeeId, day);
                        string annotation = "Leave : " + mode + " - Loss Of Pay";
                        if (attendance == null || attendance.AttStatus == null)
                            attendanceDal.InsertDailyAttendance(employeeId, day, annotation, 0);
                        else if (!string.IsNullOrEmpty(attendance.AttStatus))
                            attendanceDal.UpdateDailyAttendance(employeeId, day, attendance.AttStatus + ", " + annotation, 0);
                    }
                }

                return Ok(new { success = true, message = isPaid
                    ? "Leave request submitted successfully and is pending approval."
                    : "Loss Of Pay leave recorded and approved as per the desktop leave workflow." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Leave request save failed for EmpID {0}: {1}", employeeId, ex);
                return InternalServerError();
            }
        }

        public sealed class LeaveRequestDto
        {
            public int LeaveTypeId { get; set; }
            public string LeaveFrom { get; set; }
            public string LeaveTo { get; set; }
            public string LeaveMode { get; set; }
            public string LeaveNote { get; set; }
            public bool AllowBackDated { get; set; }
        }

        private static string GetDesktopStatus(string approvalComments, string rejectionComments, bool canceled)
        {
            approvalComments = approvalComments ?? string.Empty;
            rejectionComments = rejectionComments ?? string.Empty;

            // This follows frmCurrentUserLeaveMaster.RefreshLeavesHistoryList.
            if (approvalComments == "Not yet Approved" ||
                approvalComments == "Not yet Rejected")
                return "Pending";

            if (approvalComments.StartsWith("Approved", StringComparison.Ordinal))
                return approvalComments;

            if (rejectionComments.StartsWith("Rejected", StringComparison.Ordinal))
                return rejectionComments;

            return string.Empty;
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            var expected = System.Configuration.ConfigurationManager
                .AppSettings["WebStaffSyncProfileApiKey"];

            if (string.IsNullOrWhiteSpace(expected))
                return false;

            System.Collections.Generic.IEnumerable<string> suppliedValues;
            if (!Request.Headers.TryGetValues(ApiKeyHeader, out suppliedValues))
                return false;

            var supplied = suppliedValues.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(supplied))
                return false;

            return FixedTimeEquals(expected, supplied);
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
    }
}
