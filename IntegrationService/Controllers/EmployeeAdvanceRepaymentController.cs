using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Employee-scoped advance repayment API. Uses the existing StaffSync DAL transaction method.
    /// </summary>
    [RoutePrefix("api/employee-advances")]
    public class EmployeeAdvanceRepaymentController : ApiController
    {
        [HttpPost]
        [Route("repayments/{employeeId:int}")]
        public IHttpActionResult SaveRepayment(int employeeId, AdvanceRepaymentApiModel model)
        {
            if (employeeId <= 0 || model == null || model.RequestId <= 0 ||
                string.IsNullOrWhiteSpace(model.RequestCode) ||
                model.Amount <= 0m ||
                (model.PaymentType != "Dr" && model.PaymentType != "Cr") ||
                !DateTime.TryParseExact(model.RepaymentDate, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime repaymentDate))
            {
                return Content(HttpStatusCode.BadRequest, new
                {
                    success = false,
                    message = "A valid advance request, payment type, repayment date and positive amount are required."
                });
            }

            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new
                {
                    success = false,
                    message = "The advance repayment request is not authorised."
                });

            try
            {
                var advanceDal = new clsAdvanceTransaction();

                // Resolve the selected advance using the authenticated employee ID.
                // This prevents repayment against another employee's request.
                var matches = advanceDal.EmployeeSpecificAdvanceInformation(employeeId, model.RequestId);
                var advance = matches == null ? null : matches.FirstOrDefault(x =>
                    x != null &&
                    x.EmpID == employeeId &&
                    x.EmpAdvanceRequestID == model.RequestId &&
                    string.Equals(x.EmpAdvReqCode, model.RequestCode, StringComparison.OrdinalIgnoreCase));

                if (advance == null)
                    return Content(HttpStatusCode.NotFound, new
                    {
                        success = false,
                        message = "The selected advance request was not found for your employee account."
                    });

                bool fullyApproved =
                    advance.RequestedToStatus &&
                    string.Equals(advance.RequestedToComments, "Approved", StringComparison.OrdinalIgnoreCase) &&
                    advance.RequestMovedToStatus &&
                    string.Equals(advance.RequestMovedToComments, "Approved", StringComparison.OrdinalIgnoreCase);

                if (!fullyApproved)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "Only fully approved advance requests can receive repayments."
                    });

                decimal closingBalance = advance.CBalance;
                decimal installmentAmount = advance.AdvanceInstallment;
                DateTime lastTransactionDate = advance.LastRepayDate;

                if (closingBalance <= 0m)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "This advance has already been fully recovered."
                    });

                if (repaymentDate.Date > DateTime.Today)
                    return Content(HttpStatusCode.BadRequest, new
                    {
                        success = false,
                        message = "Repayment Date cannot be in the future."
                    });

                if (lastTransactionDate != DateTime.MinValue &&
                    repaymentDate.Date < lastTransactionDate.Date)
                    return Content(HttpStatusCode.BadRequest, new
                    {
                        success = false,
                        message = "Repayment Date cannot be earlier than the previous transaction date."
                    });

                if (model.Amount > closingBalance)
                    return Content(HttpStatusCode.BadRequest, new
                    {
                        success = false,
                        message = "Repayment amount cannot be greater than the closing balance."
                    });

                if (installmentAmount > 0m && model.Amount > installmentAmount)
                    return Content(HttpStatusCode.BadRequest, new
                    {
                        success = false,
                        message = "Repayment amount cannot be greater than the installment amount."
                    });

                decimal newClosingBalance = closingBalance - model.Amount;

                // Match frmEmpAdvanceRepayment.btnSaveDetails_Click exactly.
                int transactionId = advanceDal.InsertAdvanceTransaction(
                    advance.EmpAdvReqCode,
                    advance.EmpAdvanceRequestID,
                    repaymentDate,
                    closingBalance,
                    0m,
                    model.Amount,
                    newClosingBalance,
                    model.PaymentType,
                    (model.Comments ?? string.Empty).Trim(),
                    0);

                if (transactionId <= 0)
                    return Content(HttpStatusCode.InternalServerError, new
                    {
                        success = false,
                        message = "The repayment transaction could not be saved."
                    });

                if (newClosingBalance == 0m)
                    advanceDal.CloseEmployeeSpecificAdvanceRequest(advance.EmpAdvanceRequestID);

                return Ok(new
                {
                    success = true,
                    transactionId = transactionId,
                    requestId = advance.EmpAdvanceRequestID,
                    requestCode = advance.EmpAdvReqCode,
                    repaymentDate = repaymentDate.ToString("yyyy-MM-dd"),
                    repaymentAmount = model.Amount,
                    previousBalance = closingBalance,
                    closingBalance = newClosingBalance,
                    advanceClosed = newClosingBalance == 0m,
                    message = newClosingBalance == 0m
                        ? "Advance repayment saved successfully. The advance is now fully recovered and has been closed."
                        : "Advance repayment details saved successfully."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Advance repayment failed for employee {0}, request {1}: {2}",
                    employeeId, model.RequestId, ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Advance repayment could not be saved. Check the IntegrationService log for details."
                });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = System.Configuration.ConfigurationManager
                .AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = null;

            if (Request.Headers.Contains("X-StaffSync-Profile-Key"))
                suppliedKey = Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault();

            if (string.IsNullOrWhiteSpace(configuredKey) ||
                configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" ||
                string.IsNullOrWhiteSpace(suppliedKey))
                return false;

            byte[] expected = Encoding.UTF8.GetBytes(configuredKey);
            byte[] supplied = Encoding.UTF8.GetBytes(suppliedKey);
            if (expected.Length != supplied.Length) return false;

            int difference = 0;
            for (int i = 0; i < expected.Length; i++)
                difference |= expected[i] ^ supplied[i];
            return difference == 0;
        }
    }

    public class AdvanceRepaymentApiModel
    {
        public int RequestId { get; set; }
        public string RequestCode { get; set; }
        public string RepaymentDate { get; set; }
        public decimal Amount { get; set; }
        public string PaymentType { get; set; }
        public string Comments { get; set; }
    }
}
