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

                // Calculate leave utilisation from approved, non-cancelled transactions,
                // grouped by leave type. Do not use the entitlement table's UsedLeaves
                // or BalanceLeaves values here because they can be stale/inconsistent
                // with the actual approved transaction history.
                var approvedUsageByLeaveType = history
                    .Where(x =>
                        !x.Canceled &&
                        GetDesktopStatus(
                            x.LeaveApprovalComments,
                            x.LeaveRejectionComments,
                            x.Canceled).StartsWith("Approved", StringComparison.Ordinal))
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
                        string leaveType = (x.LeaveTypeTitle ?? string.Empty).Trim();
                        decimal allotted = Convert.ToDecimal(x.TotalLeaves);
                        decimal used = 0m;

                        if (!string.IsNullOrWhiteSpace(leaveType))
                            approvedUsageByLeaveType.TryGetValue(leaveType, out used);

                        // Prevent a negative balance if historical transactions exceed
                        // the current entitlement allocation.
                        decimal balance = Math.Max(0m, allotted - used);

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
                    leaveDuration = x.LeaveDuration,
                    leaveMode = GetStringProperty(x, "LeaveMode"),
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

        private static string GetStringProperty(object instance, string propertyName)
        {
            if (instance == null || string.IsNullOrWhiteSpace(propertyName))
                return string.Empty;

            var property = instance.GetType().GetProperty(propertyName);
            if (property == null)
                return string.Empty;

            var value = property.GetValue(instance, null);
            return value == null ? string.Empty : Convert.ToString(value);
        }

        private static string GetDesktopStatus(string approvalComments, string rejectionComments, bool canceled)
        {
            approvalComments = approvalComments ?? string.Empty;
            rejectionComments = rejectionComments ?? string.Empty;

            // Cancellation takes precedence over the approval/rejection comments.
            if (canceled)
                return "Cancelled";

            // Keep the same decision order as the desktop Leave History,
            // but expose concise, consistent status labels to WebStaffSync.
            if (approvalComments == "Not yet Approved" ||
                approvalComments == "Not yet Rejected")
                return "Pending";

            if (approvalComments.StartsWith("Approved", StringComparison.OrdinalIgnoreCase))
                return "Approved";

            if (rejectionComments.StartsWith("Rejected", StringComparison.OrdinalIgnoreCase))
                return "Rejected";

            // A transaction without a completed approval/rejection decision
            // remains pending in the employee-facing register.
            return "Pending";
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
