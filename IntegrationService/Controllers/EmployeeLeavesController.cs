using System;
using System.Linq;
using System.Net;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Employee self-service leave information and leave request submission.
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

                /*
                 * Usage must be based on transaction approval status, not the
                 * entitlement table's UsedLeaves value. The latter can already
                 * include Pending requests in the desktop workflow.
                 *
                 * Per the requested StaffSync rule, only Approved and Rejected
                 * non-cancelled transactions contribute to Usage Leave Count.
                 * Pending and Cancelled transactions do not consume usage.
                 */
                var usageByLeaveType = history
                    .Where(x => x != null &&
                                !x.Canceled &&
                                IsCountableUsageStatus(
                                    GetDesktopStatus(
                                        x.LeaveApprovalComments,
                                        x.LeaveRejectionComments,
                                        x.Canceled)))
                    .GroupBy(
                        x => (x.LeaveTypeTitle ?? string.Empty).Trim(),
                        StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        group => group.Key,
                        group => group.Sum(x => Convert.ToDecimal(x.LeaveDuration)),
                        StringComparer.OrdinalIgnoreCase);

                var entitlementRows = (entitlements ?? new System.Collections.Generic.List<ModelStaffSync.LeaveEntitlementInfo>())
                    .Select(x =>
                    {
                        var leaveType = (x.LeaveTypeTitle ?? string.Empty).Trim();
                        var allotted = Convert.ToDecimal(x.TotalLeaves);

                        decimal used;
                        if (!usageByLeaveType.TryGetValue(leaveType, out used))
                            used = 0m;

                        // Recalculate balance from approved/rejected usage so
                        // Pending applications do not reduce the displayed balance.
                        var balance = Math.Max(0m, allotted - used);

                        return new
                        {
                            // Required by MyLeavesController.RequestLeave().
                            // Without this ID, the browser posts LeaveTypeId = 0
                            // and the request is rejected by MVC validation.
                            leaveTypeId = x.LeaveTypeID,
                            leaveType = x.LeaveTypeTitle,
                            totalLeaves = allotted,
                            usedLeaves = used,
                            balanceLeaves = balance
                        };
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
                    leaveMode = x.LeaveMode,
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
                    availableLeave = totalBalance,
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


        public sealed class LeaveRequestInput
        {
            public int LeaveTypeId { get; set; }
            public DateTime LeaveFrom { get; set; }
            public DateTime LeaveTo { get; set; }
            public string LeaveMode { get; set; }
            public string LeaveNote { get; set; }
            public bool AllowBackDated { get; set; }
        }

        [HttpPost]
        [Route("{employeeId:int}/request")]
        public IHttpActionResult RequestLeave(int employeeId, [FromBody] LeaveRequestInput input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Unauthorized();

            if (employeeId <= 0 || input == null || input.LeaveTypeId <= 0)
                return BadRequest("Please provide valid employee and leave details.");

            DateTime leaveFrom = input.LeaveFrom.Date;
            DateTime leaveTo = input.LeaveTo.Date;
            if (leaveFrom == DateTime.MinValue || leaveTo == DateTime.MinValue || leaveTo < leaveFrom)
                return BadRequest("Please select valid leave dates.");

            string leaveMode = (input.LeaveMode ?? string.Empty).Trim();
            if (leaveMode != "Full Day" && leaveMode != "First Half" && leaveMode != "Second Half")
                return BadRequest("Invalid leave duration mode.");

            if (!input.AllowBackDated && leaveFrom < DateTime.Today)
                return BadRequest("Back-dated leave requests are not allowed.");

            if (leaveMode != "Full Day" && leaveFrom != leaveTo)
                return BadRequest("Half-day leave can only be requested for one date.");

            try
            {
                // Resolve the employee's Reporting Manager from the server-side
                // employee master. Do not use the logged-in employee ID as approver.
                var employeeDal = new clsEmployeeMaster();
                var employee = employeeDal.GetSelectedEmployeeInfo(employeeId);
                if (employee == null || employee.EmpID != employeeId)
                    return Content(HttpStatusCode.NotFound, new
                    {
                        success = false,
                        message = "The employee record could not be found."
                    });

                int reportingManagerId = employee.EmpRepManID;
                if (reportingManagerId <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "A reporting manager is not configured for this employee. Please contact HR."
                    });

                var leaveTR = new clsLeaveTRList();
                int leaveMasId = leaveTR.getMaxLeaveMasID(employeeId);
                if (leaveMasId <= 0)
                    return BadRequest("Employee leave entitlement was not found.");

                // IsLeavePaidOrNot queries LeaveTypeMas by LeaveTypeID.
                // LOP needs the desktop attendance update workflow and is intentionally
                // not submitted through this paid-leave endpoint.
                if (!leaveTR.IsLeavePaidOrNot(input.LeaveTypeId))
                    return BadRequest("Loss of Pay leave requests must be submitted through the existing LOP workflow.");

                decimal requestedDuration = leaveMode == "Full Day"
                    ? Convert.ToDecimal((leaveTo - leaveFrom).Days + 1)
                    : 0.5m;

                decimal currentBalance = leaveTR.getSpecificLeaveTypeBalance(leaveMasId, input.LeaveTypeId);
                if (requestedDuration > currentBalance)
                    return BadRequest("Insufficient leave balance for the selected leave type.");

                // Check all dates before writing any transaction.
                for (DateTime date = leaveFrom; date <= leaveTo; date = date.AddDays(1))
                {
                    if (leaveTR.AttendanceExistsForToday(employeeId, date, input.LeaveTypeId, leaveMode))
                        return BadRequest("A leave request already exists for " + date.ToString("dd-MMM-yyyy") + ".");
                }

                DateTime now = DateTime.Now;
                string note = (input.LeaveNote ?? string.Empty).Replace("'", "''");
                int insertedCount = 0;

                if (leaveMode == "Full Day")
                {
                    for (DateTime date = leaveFrom; date <= leaveTo; date = date.AddDays(1))
                    {
                        int result = leaveTR.InsertLeaveTransaction(
                            employeeId, input.LeaveTypeId, now, note, date, date, 1.0m,
                            leaveMode, now, "Not yet Approved", now, "Not yet Rejected", reportingManagerId);
                        if (result <= 0)
                        {
                            System.Diagnostics.Trace.TraceError(
                                "Leave insert failed. EmployeeID={0}; LeaveTypeID={1}; Date={2}",
                                employeeId, input.LeaveTypeId, date);
                            return InternalServerError();
                        }
                        insertedCount++;
                    }
                }
                else
                {
                    int result = leaveTR.InsertLeaveTransaction(
                        employeeId, input.LeaveTypeId, now, note, leaveFrom, leaveTo, 0.5m,
                        leaveMode, now, "Not yet Approved", now, "Not yet Rejected", reportingManagerId);
                    if (result <= 0)
                        return InternalServerError();
                    insertedCount = 1;
                }

                if (insertedCount == 0)
                    return InternalServerError();

                decimal newBalance = currentBalance - requestedDuration;
                int balanceResult = leaveTR.UpdateSpecificLeaveTypeBalance(
                    leaveMasId, input.LeaveTypeId, newBalance);
                if (balanceResult <= 0)
                {
                    System.Diagnostics.Trace.TraceError(
                        "Leave balance update failed. EmployeeID={0}; LeaveMasID={1}; LeaveTypeID={2}",
                        employeeId, leaveMasId, input.LeaveTypeId);
                    return InternalServerError();
                }

                return Ok(new { success = true, message = "Leave request submitted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Leave request failed for EmployeeID {0}: {1}", employeeId, ex);
                return InternalServerError();
            }
        }

        private static bool IsCountableUsageStatus(string status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return false;

            return status.StartsWith("Approved", StringComparison.OrdinalIgnoreCase) ||
                   status.StartsWith("Rejected", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetDesktopStatus(string approvalComments, string rejectionComments, bool canceled)
        {
            approvalComments = approvalComments ?? string.Empty;
            rejectionComments = rejectionComments ?? string.Empty;

            if (canceled)
                return "Cancelled";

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
