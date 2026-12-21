using System;
using System.Linq;
using System.Net;
using System.Web.Http;
using DALStaffSync;
using ModelStaffSync;

namespace IntegrationService.Controllers
{
    // WebStaffSync server-to-server endpoint. ClientID is resolved from the
    // authenticated Global Administrator's employee record, not configuration
    // and never from browser-supplied data.
    [RoutePrefix("api/leave-approvals")]
    public sealed class LeaveApprovalsController : ApiController
    {
        private const string ApiKeyHeader = "X-StaffSync-Profile-Key";

        [HttpGet]
        [Route("pending")]
        public IHttpActionResult Pending(int approverId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Unauthorized();
            if (approverId <= 0) return BadRequest("A valid approver identity is required.");

            try
            {
                int clientId = ResolveEmployeeClientId(approverId);
                if (clientId <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "ClientID could not be resolved for the authenticated approver. Verify the approver's EmpMas record and active tenant database."
                    });

                var rows = new clsLeaveTRList().getPendingLeaveApprovalList(clientId)
                    ?? new System.Collections.Generic.List<PendingLeaveApprovalList>();

                // Retain the tenant filter and additionally show only requests
                // assigned to the currently authenticated approver.
                rows = rows
                    .Where(x => x.ApprovedOrRejectedByEmpID == approverId)
                    .ToList();

                return Ok(new { success = true, items = rows });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Pending leave approval lookup failed for approver {0}: {1}", approverId, ex);
                return InternalServerError();
            }
        }

        [HttpPost]
        [Route("approve")]
        public IHttpActionResult Approve(LeaveApprovalDecision request) => SaveDecision(request, true);

        [HttpPost]
        [Route("reject")]
        public IHttpActionResult Reject(LeaveApprovalDecision request) => SaveDecision(request, false);

        private IHttpActionResult SaveDecision(LeaveApprovalDecision request, bool approve)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Unauthorized();
            if (request == null || request.LeaveTRID <= 0 || request.EmpID <= 0 || request.ApproverID <= 0)
                return BadRequest("Invalid leave decision details.");

            try
            {
                int clientId = ResolveEmployeeClientId(request.ApproverID);
                if (clientId <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "ClientID could not be resolved for the authenticated approver."
                    });

                var leave = new clsLeaveTRList();
                var pending = leave.getPendingLeaveApprovalList(clientId);
                var row = pending?.FirstOrDefault(x =>
                    x.LeaveTRID == request.LeaveTRID &&
                    x.EmpID == request.EmpID &&
                    x.ApprovedOrRejectedByEmpID == request.ApproverID);

                if (row == null)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "The leave request is no longer pending or does not belong to this tenant."
                    });

                int result;

                if (approve)
                {
                    // Retrieve the exact leave transaction details. The WebStaffSync
                    // request flow creates one transaction per date for full-day
                    // requests and one transaction for a half-day request.
                    var details = leave.getSpecificEmployeeSpecificLeaveInfo(request.LeaveTRID);
                    var detail = details == null
                        ? null
                        : details.FirstOrDefault(x => x.EmpID == request.EmpID);

                    if (detail == null)
                        return Content(HttpStatusCode.Conflict, new
                        {
                            success = false,
                            message = "The leave transaction details could not be loaded."
                        });

                    DateTime attendanceDate = detail.ActualLeaveDateFrom.Date;
                    if (attendanceDate == DateTime.MinValue)
                        return BadRequest("The leave attendance date is invalid.");

                    string leaveAttendanceStatus = "Leave : " + (row.LeaveTypeTitle ?? string.Empty);

                    // 1. Update EmpDailyAttendanceInfo, using the same DAL methods
                    // as the desktop frmLeavesApproval Save handler.
                    var attendance = new clsAttendanceMas();
                    var existingAttendance = attendance.GetEmployeeSpecificDailyAttendanceInfo(
                        request.EmpID, attendanceDate);

                    if (existingAttendance == null ||
                        string.IsNullOrWhiteSpace(existingAttendance.AttStatus))
                    {
                        if (attendance.InsertDailyAttendance(
                            request.EmpID, attendanceDate,
                            leaveAttendanceStatus, request.LeaveTRID) <= 0)
                        {
                            return Content(HttpStatusCode.Conflict, new
                            {
                                success = false,
                                message = "Daily attendance could not be inserted. The leave request remains pending."
                            });
                        }
                    }
                    else if (string.Equals(
                        existingAttendance.AttStatus.Trim(),
                        "Present",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        if (attendance.UpdateDailyAttendance(
                            request.EmpID, attendanceDate,
                            leaveAttendanceStatus, request.LeaveTRID) <= 0)
                        {
                            return Content(HttpStatusCode.Conflict, new
                            {
                                success = false,
                                message = "Daily attendance could not be updated. The leave request remains pending."
                            });
                        }
                    }
                    else if (existingAttendance.AttStatus.IndexOf(
                        leaveAttendanceStatus,
                        StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        string combinedStatus =
                            existingAttendance.AttStatus + ", " + leaveAttendanceStatus;

                        if (attendance.UpdateDailyAttendance(
                            request.EmpID, attendanceDate,
                            combinedStatus, request.LeaveTRID) <= 0)
                        {
                            return Content(HttpStatusCode.Conflict, new
                            {
                                success = false,
                                message = "Daily attendance could not be updated. The leave request remains pending."
                            });
                        }
                    }

                    // 2. Update MnthlyAttdInfo for the relevant day.
                    DateTime attendanceMonth =
                        new DateTime(attendanceDate.Year, attendanceDate.Month, 1);

                    var monthlyAttendance = new clsEmpMnthlyAttdInfo();
                    var monthlyRows = monthlyAttendance.getEmployeeMonthlyAttendanceInfo(
                        request.EmpID, attendanceMonth);

                    int monthlySlNo =
                        monthlyRows != null && monthlyRows.Count > 0
                            ? monthlyRows[0].SlNo
                            : monthlyAttendance.InsertMonthlyAttendanceInfo(
                                request.EmpID, attendanceMonth);

                    if (monthlySlNo <= 0)
                        return Content(HttpStatusCode.Conflict, new
                        {
                            success = false,
                            message = "Monthly attendance could not be created. The leave request remains pending."
                        });

                    if (monthlyAttendance.UpdateMonthlyAttendanceInfo(
                        monthlySlNo,
                        request.EmpID,
                        attendanceMonth,
                        "Day" + attendanceDate.Day,
                        leaveAttendanceStatus) <= 0)
                    {
                        return Content(HttpStatusCode.Conflict, new
                        {
                            success = false,
                            message = "Monthly attendance could not be updated. The leave request remains pending."
                        });
                    }

                    // 3. Mark the leave approved only after attendance operations succeed.
                    result = leave.ApproveLeave(
                        request.LeaveTRID,
                        request.EmpID,
                        request.Comments ?? string.Empty,
                        request.ApproverID);

                    if (result > 0)
                    {
                        // Preserve the current version's LeaveMas aggregate balance update.
                        // The web request flow has already reserved the specific entitlement;
                        // this updates only the aggregate LeaveMas balance.
                        int leaveMasId = leave.getMaxLeaveMasID(request.EmpID);
                        decimal currentOverallBalance = leave.getBalanceLeave(request.EmpID);
                        decimal approvedDuration = Convert.ToDecimal(row.LeaveDuration);
                        decimal newOverallBalance = currentOverallBalance - approvedDuration;

                        if (leaveMasId <= 0 ||
                            leave.UpdateEmployeeLeaveBalance(
                                leaveMasId,
                                request.EmpID,
                                currentOverallBalance,
                                newOverallBalance,
                                DateTime.Now) <= 0)
                        {
                            System.Diagnostics.Trace.TraceError(
                                "LeaveMas balance update failed after approval. EmployeeID={0}; LeaveMasID={1}; LeaveTRID={2}; CurrentBalance={3}; ApprovedDuration={4}.",
                                request.EmpID, leaveMasId, request.LeaveTRID,
                                currentOverallBalance, approvedDuration);

                            return InternalServerError();
                        }
                    }
                }
                else
                {
                    // Preserve the current rejection workflow; rejection does not update attendance.
                    result = leave.RejectLeave(
                        request.LeaveTRID,
                        request.EmpID,
                        request.Comments ?? string.Empty,
                        request.ApproverID);
                }

                if (result <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "The leave transaction was not updated."
                    });

                return Ok(new
                {
                    success = true,
                    message = approve ? "Leave approved." : "Leave rejected."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Leave decision failed for transaction {0}: {1}", request.LeaveTRID, ex);
                return InternalServerError();
            }
        }

        private static int ResolveEmployeeClientId(int employeeId)
        {
            // This is the same established StaffSync tenant-resolution pattern
            // used by EmployeeAdvanceController: resolve ClientID from EmpMas.
            return new clsEmployeeMaster().GetEmployeeClientID(employeeId);
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = System.Configuration.ConfigurationManager
                .AppSettings["WebStaffSyncProfileApiKey"];
            if (string.IsNullOrWhiteSpace(expected)) return false;

            System.Collections.Generic.IEnumerable<string> values;
            if (!Request.Headers.TryGetValues(ApiKeyHeader, out values)) return false;
            string supplied = values.FirstOrDefault();
            return FixedTimeEquals(expected, supplied);
        }

        private static bool FixedTimeEquals(string left, string right)
        {
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right) || left.Length != right.Length)
                return false;
            int difference = 0;
            for (int i = 0; i < left.Length; i++) difference |= left[i] ^ right[i];
            return difference == 0;
        }
    }

    public sealed class LeaveApprovalDecision
    {
        public int LeaveTRID { get; set; }
        public int EmpID { get; set; }
        public int ApproverID { get; set; }
        public string Comments { get; set; }
    }
}
