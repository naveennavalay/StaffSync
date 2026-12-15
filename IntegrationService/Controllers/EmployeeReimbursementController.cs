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
                DataTable reimbursementTypes = dal.GetActiveReimbursementTypes();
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
                    reimbursementTypes = reimbursementTypes.AsEnumerable().Select(r => new { reimbID = ReadInt(r, "ReimbID"), reimbursementTitle = ReadString(r, "ReimbTitle") }).ToList(),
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


        [HttpPost, Route("{employeeId:int}/requests")]
        public IHttpActionResult CreateRequest(int employeeId, CreateReimbursementRequestModel model)
        {
            if (employeeId <= 0) return BadRequest("A valid employee identity is required.");
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." });
            if (model == null) return BadRequest("Request details are required.");
            if (model.ReimbID <= 0) return BadRequest("Please select a valid reimbursement type.");
            if (model.Amount <= 0m) return BadRequest("Please enter an amount greater than zero.");
            if (model.RequestDate == default(DateTime) || model.RequestDate.Date > DateTime.Today)
                return BadRequest("Please select a valid request date that is not in the future.");
            if (model.Description != null && model.Description.Length > 4000)
                return BadRequest("The request description cannot exceed 4000 characters.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(employeeId);
                if (clientId <= 0) return NotFound();
                var dal = new clsEmpReimbursRequestInfo();
                int requestId = dal.CreateEmployeeReimbursementRequest(employeeId, model.ReimbID, model.RequestDate.Date,
                    model.Amount, model.IncludeInNextPayslipProcess, model.Description ?? String.Empty);
                if (requestId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The reimbursement request could not be saved." });
                return Ok(new { success = true, requestId, requestCode = "RMB-REQ-" + requestId.ToString().PadLeft(4, '0'), message = "Reimbursement request submitted successfully." });
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Unable to save the reimbursement request.", detail = ex.Message });
            }
        }

        public sealed class CreateReimbursementRequestModel
        {
            public int ReimbID { get; set; }
            public decimal Amount { get; set; }
            public DateTime RequestDate { get; set; }
            public bool IncludeInNextPayslipProcess { get; set; }
            public string Description { get; set; }
        }



        // Returns the selected employee's in-progress reimbursement payment details.
        [HttpGet, Route("{employeeId:int}/payments/{requestId:int}")]
        public IHttpActionResult PaymentRequestDetails(int employeeId, int requestId)
        {
            if (employeeId <= 0 || requestId <= 0)
                return BadRequest("A valid employee and reimbursement request are required.");
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." });

            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(employeeId);
                if (clientId <= 0) return NotFound();

                var dal = new clsEmpReimbursRequestInfo();
                var matches = dal.getSelectedReimbursmentPaymentPendingList(requestId);
                var selected = matches == null ? null : matches.FirstOrDefault(x =>
                    x.EmpID == employeeId && x.ClientID == clientId &&
                    x.ReimbRequestID == requestId && x.CBalance > 0m);

                if (selected == null)
                    return Content(HttpStatusCode.NotFound, new { success = false, message = "The selected reimbursement request is not available for this employee or has no outstanding balance." });

                var transactions = dal.getReimbursmentTransactionList(requestId) ??
                    new System.Collections.Generic.List<ModelStaffSync.ReimbursementTransactionList>();

                return Ok(new
                {
                    success = true,
                    request = new
                    {
                        requestId = selected.ReimbRequestID,
                        requestCode = selected.ReimbRequestCode,
                        reimbursementType = selected.ReimbTitle,
                        description = selected.ReimbRequestDescription,
                        requestDate = selected.ReimbRequestDate,
                        requestStatus = selected.ReimbRequestStatus,
                        employeeCode = selected.EmpCode,
                        employeeName = selected.EmpName,
                        designation = selected.DesignationTitle,
                        department = selected.DepartmentTitle,
                        openingBalance = selected.CBalance,
                        currentBalance = selected.CBalance
                    },
                    transactions = transactions
                });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Unable to load the selected reimbursement payment details.",
                    detail = ex.Message
                });
            }
        }

        // Records a reimbursement debit using the same ledger workflow as WinForms.
        [HttpPost, Route("{employeeId:int}/payments")]
        public IHttpActionResult SavePayment(int employeeId, SaveReimbursementPaymentModel model)
        {
            if (employeeId <= 0)
                return BadRequest("A valid employee identity is required.");
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." });
            if (model == null || model.RequestId <= 0)
                return BadRequest("Please select a valid reimbursement request.");
            if (model.Amount <= 0m)
                return BadRequest("Please enter a payment amount greater than zero.");
            if (model.PaymentDate == default(DateTime) || model.PaymentDate.Date > DateTime.Today)
                return BadRequest("Please select a valid payment date that is not in the future.");
            if (model.Comments != null && model.Comments.Length > 1000)
                return BadRequest("Payment comments cannot exceed 1000 characters.");

            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(employeeId);
                if (clientId <= 0) return NotFound();

                var dal = new clsEmpReimbursRequestInfo();
                var matches = dal.getSelectedReimbursmentPaymentPendingList(model.RequestId);
                var selected = matches == null ? null : matches.FirstOrDefault(x =>
                    x.EmpID == employeeId && x.ClientID == clientId &&
                    x.ReimbRequestID == model.RequestId && x.CBalance > 0m);

                if (selected == null)
                    return Content(HttpStatusCode.NotFound, new { success = false, message = "The selected reimbursement request is not available for this employee or has no outstanding balance." });
                if (model.Amount > selected.CBalance)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Payment amount cannot exceed the outstanding balance." });

                int transactionId = dal.RecordReimbursementPayment(
                    clientId, model.RequestId, model.PaymentDate.Date,
                    model.Amount, model.Comments ?? String.Empty);

                if (transactionId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The reimbursement payment could not be saved. Please refresh the request and try again." });

                return Ok(new
                {
                    success = true,
                    transactionId,
                    message = "Reimbursement payment saved successfully."
                });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Unable to save the reimbursement payment.",
                    detail = ex.Message
                });
            }
        }

        public sealed class SaveReimbursementPaymentModel
        {
            public int RequestId { get; set; }
            public DateTime PaymentDate { get; set; }
            public decimal Amount { get; set; }
            public string Comments { get; set; }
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
