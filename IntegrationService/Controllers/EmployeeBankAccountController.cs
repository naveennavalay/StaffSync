using System;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;
using DALStaffSync;
using ModelStaffSync;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/employee-bank-account")]
    public sealed class EmployeeBankAccountController : ApiController
    {
        [HttpGet, Route("{adminEmployeeId:int}/{employeeId:int}")]
        public IHttpActionResult Get(int adminEmployeeId, int employeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The bank information request is not authorised." });
            if (adminEmployeeId <= 0 || employeeId <= 0) return BadRequest("A valid administrator and employee are required.");
            try
            {
                var employees = new clsEmployeeMaster();
                int clientId = employees.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employees.GetEmployeeClientID(employeeId) != clientId) return NotFound();
                var bankDal = new clsBankMas();
                var current = bankDal.GetEmployeeSpecificBankInfo(employeeId);
                return Ok(new { success = true, banks = bankDal.GetFullBanksList() ?? new System.Collections.Generic.List<BankDetailsInfo>(), employeeBank = current });
            }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError("Employee bank account retrieval failed for {0}: {1}", employeeId, ex); return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Bank information could not be retrieved." }); }
        }

        [HttpPost, Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult Save(int adminEmployeeId, [FromBody] BankAccountSaveRequest model)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The bank account save request is not authorised." });
            if (adminEmployeeId <= 0 || model == null || model.EmployeeId <= 0) return BadRequest("A valid administrator and employee are required.");
            string accountNumber = (model.AccountNumber ?? string.Empty).Trim();
            if (accountNumber.Length == 0 || accountNumber.Length > 40 || model.BankId <= 0) return BadRequest("Please enter a valid account number and select a bank.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employeeDal.GetEmployeeClientID(model.EmployeeId) != clientId) return NotFound();
                var bankDal = new clsBankMas();
                var banks = bankDal.GetFullBanksList() ?? new System.Collections.Generic.List<BankDetailsInfo>();
                if (!banks.Any(x => x.BankID == model.BankId)) return BadRequest("The selected bank is not available. Refresh the bank list and try again.");
                var existing = bankDal.GetEmployeeSpecificBankInfo(model.EmployeeId);
                int affected;
                if (existing != null && existing.EmpBankID > 0)
                {
                    affected = bankDal.UpdateEmployeeBankReference(existing.EmpBankID, model.EmployeeId, accountNumber, model.BankId, true);
                    if (affected == 0) affected = bankDal.InsertEmployeeBankReference(model.EmployeeId, accountNumber, model.BankId, true);
                }
                else affected = bankDal.InsertEmployeeBankReference(model.EmployeeId, accountNumber, model.BankId, true);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "The employee bank account was not saved. Please verify the bank record and try again." });
                return Ok(new { success = true, message = "Bank account information saved successfully." });
            }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError("Employee bank account save failed for {0}: {1}", model.EmployeeId, ex); return Content(HttpStatusCode.Conflict, new { success = false, message = "Bank account information could not be saved." }); }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key") ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (string.IsNullOrWhiteSpace(configuredKey) || configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || string.IsNullOrWhiteSpace(suppliedKey)) return false;
            using (var sha = SHA256.Create()) { byte[] expected = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey)); byte[] actual = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey)); int diff = expected.Length ^ actual.Length; for (int i = 0; i < expected.Length; i++) diff |= expected[i] ^ actual[i]; return diff == 0; }
        }
    }

    public sealed class BankAccountSaveRequest
    {
        public int EmployeeId { get; set; }
        public int BankId { get; set; }
        public string AccountNumber { get; set; }
    }
}
