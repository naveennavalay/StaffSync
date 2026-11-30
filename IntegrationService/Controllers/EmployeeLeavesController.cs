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
