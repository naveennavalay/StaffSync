using System;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Http;
using DALStaffSync;
using Newtonsoft.Json;

namespace IntegrationService.Controllers
{
    // Mirrors the trusted WebStaffSync -> IntegrationService boundary used by My Assets.
    [RoutePrefix("api/employee-reimbursements")]
    public sealed class EmployeeReimbursementController : ApiController
    {
        [HttpGet, Route("{employeeId:int}")]
        public IHttpActionResult Dashboard(int employeeId)
        {
            if (employeeId <= 0) return BadRequest("A valid employee identity is required.");
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." });

            int clientId;
            try { clientId = new clsEmployeeMaster().GetEmployeeClientID(employeeId); }
            catch (Exception ex) { return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Unable to resolve the employee's client.", detail = ex.Message }); }
            if (clientId <= 0) return NotFound();

            try
            {
                var dal = new clsEmpReimbursRequestInfo();
                DataTable requests = dal.GetEmployeeReimbursementDashboardRequests(employeeId);
                DataTable approvedTransactionTable = dal.GetEmployeeApprovedReimbursementTransactions(employeeId);
                var approvedTransactions = approvedTransactionTable.AsEnumerable().Select(r => new
                {
                    employeeCode = ReadString(r, "EmpCode"),
                    employeeName = ReadString(r, "EmpName"),
                    reimbursementRequestId = ReadInt(r, "ReimbursRequestID"),
                    approvalRequestCode = ReadString(r, "ApprovalRequestCode"),
                    approvalRequestDate = ReadDate(r, "ApprovalRequestDate"),
                    approvedRequestAmount = ReadDecimal(r, "ApprovedRequestAmount"),
                    reimbursementTitle = ReadString(r, "ReimbursementTitle"),
                    transactionRequestId = ReadInt(r, "ReimbRequestID"),
                    transactionRequestCode = ReadString(r, "TransactionRequestCode"),
                    transactionRequestDate = ReadDate(r, "TransactionRequestDate"),
                    description = ReadString(r, "Description"),
                    transactionRequestStatus = ReadString(r, "TransactionRequestStatus"),
                    transactionId = ReadInt(r, "ReimbRequestDetailID"),
                    transactionDate = ReadDate(r, "TransactionDate"),
                    openingBalance = ReadDecimal(r, "OBalance"),
                    creditAmount = ReadDecimal(r, "CrAmount"),
                    debitAmount = ReadDecimal(r, "DrAmount"),
                    closingBalance = ReadDecimal(r, "CBalance"),
                    transactionType = ReadString(r, "TRType"),
                    comments = ReadString(r, "Comments"),
                    orderId = ReadInt(r, "OrderID")
                }).ToList();
                var paymentRows = dal.getEmpSpecificReimbursmentPaymentInfo(employeeId) ?? new System.Collections.Generic.List<ModelStaffSync.ReimbursementPaymentsPendingList>();

                var paymentsByRequest = paymentRows.GroupBy(x => x.ReimbursRequestID)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ReimbRequestTRDate).First());

                var rows = requests.AsEnumerable().Select(r =>
                {
                    int requestId = ReadInt(r, "ReimbursRequestID");
                    bool first = ReadBool(r, "FirstApprovalComplete");
                    bool second = ReadBool(r, "SecondApprovalComplete");
                    bool final = ReadBool(r, "FinalApprovalComplete");
                    bool active = ReadBool(r, "RequestIsActive");
                    bool deleted = ReadBool(r, "RequestIsDeleted");
                    string paymentStatus = ReadString(r, "PaymentStatus");
                    string status = !active || deleted ? "Rejected / Cancelled"
                        : !first ? "Pending First Approval"
                        : !second ? "Pending Second Approval"
                        : final ? (String.IsNullOrWhiteSpace(paymentStatus) ? "Approved" : paymentStatus)
                        : "In Progress";
                    ModelStaffSync.ReimbursementPaymentsPendingList payment;
                    paymentsByRequest.TryGetValue(requestId, out payment);
                    decimal approved = final ? ReadDecimal(r, "RequestAmount") : 0m;
                    decimal balance = payment == null ? 0m : payment.CBalance;
                    return new {
                        requestId,
                        requestCode = ReadString(r, "RequestCode"),
                        firstApproverEmpCode = ReadString(r, "FirstApproverEmpCode"),
                        firstApproverEmpName = ReadString(r, "FirstApproverEmpName"),
                        secondApproverEmpCode = ReadString(r, "SecondApproverEmpCode"),
                        secondApproverEmpName = ReadString(r, "SecondApproverEmpName"),
                        firstApprovalComplete = first,
                        secondApprovalComplete = second,
                        firstApprovalComments = ReadString(r, "FirstApprovalComments"),
                        secondApprovalComments = ReadString(r, "SecondApprovalComments"),
                        requestDate = ReadDate(r, "RequestDate"),
                        reimbursementTitle = ReadString(r, "ReimbursementTitle"),
                        description = ReadString(r, "Description"),
                        requestAmount = ReadDecimal(r, "RequestAmount"),
                        approvedAmount = approved,
                        balanceAmount = balance,
                        status,
                        approvalStage = ReadString(r, "ApprovalStage"),
                        transactionDate = payment == null ? (DateTime?)null : payment.ReimbRequestTRDate,
                        comments = ReadString(r, "SecondApprovalComments")
                    };
                }).ToList();

                var pending = rows.Where(x => x.status == "Pending First Approval" || x.status == "Pending Second Approval").ToList();
                var approvedRows = rows.Where(x => x.status == "Approved" || x.status == "In Progress" || x.status == "Paid" || x.status == "Completed").ToList();
                var history = rows.Where(x => x.transactionDate.HasValue || x.status == "Rejected / Cancelled" || x.status == "Paid").ToList();

                var approvedRequestRows = approvedTransactions
                    .GroupBy(x => x.reimbursementRequestId)
                    .Select(g => g.First())
                    .ToList();

                var payload = new {
                    success = true,
                    summary = new {
                        pendingCount = pending.Count,
                        approvedCount = approvedRequestRows.Count,
                        historyCount = approvedTransactions.Count,
                        totalRequested = rows.Sum(x => x.requestAmount) + approvedRequestRows.Sum(x => x.approvedRequestAmount),
                        totalApproved = approvedRequestRows.Sum(x => x.approvedRequestAmount),
                        outstandingBalance = approvedTransactions
                            .GroupBy(x => x.transactionRequestId)
                            .Select(g => g.OrderByDescending(x => x.transactionDate).ThenByDescending(x => x.orderId).First())
                            .Sum(x => x.closingBalance)
                    },
                    pendingRequests = pending,
                    approvedRequests = approvedRequestRows,
                    approvedTransactions = approvedTransactions,
                    history = approvedTransactions,
                    allRequests = rows
                };
                var response = new System.Net.Http.HttpResponseMessage(HttpStatusCode.OK) {
                    Content = new System.Net.Http.StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json")
                };
                response.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true, MustRevalidate = true };
                response.Headers.Pragma.ParseAdd("no-cache");
                return ResponseMessage(response);
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Unable to load employee reimbursement information.", detail = ex.Message });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string supplied = Request.Headers.Contains("X-StaffSync-Profile-Key") ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (String.IsNullOrWhiteSpace(expected) || expected == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || String.IsNullOrWhiteSpace(supplied)) return false;
            byte[] a = Encoding.UTF8.GetBytes(expected), b = Encoding.UTF8.GetBytes(supplied);
            if (a.Length != b.Length) return false;
            int diff = 0; for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
        private static int ReadInt(DataRow r, string n) => r[n] == DBNull.Value ? 0 : Convert.ToInt32(r[n]);
        private static decimal ReadDecimal(DataRow r, string n) => r[n] == DBNull.Value ? 0m : Convert.ToDecimal(r[n]);
        private static bool ReadBool(DataRow r, string n) => r[n] != DBNull.Value && Convert.ToBoolean(r[n]);
        private static string ReadString(DataRow r, string n) => r.Table.Columns.Contains(n) && r[n] != DBNull.Value ? Convert.ToString(r[n]) : String.Empty;
        private static DateTime? ReadDate(DataRow r, string n) => r[n] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r[n]);
    }
}
