using DALStaffSync;
using System;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/employee-management")]
    public sealed class EmployeeManagementController : ApiController
    {
        [HttpGet, Route("active-employees/{employeeId:int}")]
        public IHttpActionResult GetActiveEmployees(int employeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The employee list request is not authorised.");
            if (employeeId <= 0) return BadRequest("A valid employee identity is required.");
            try
            {
                var dal = new clsEmployeeMaster(); int clientId = dal.GetEmployeeClientID(employeeId);
                if (clientId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "ClientID could not be resolved for the authenticated employee." });
                return Ok(new { success = true, items = dal.GetActiveEmployeesByClientID(clientId) ?? new System.Collections.Generic.List<ModelStaffSync.ReportingManagerInfo>() });
            }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError("Active employee list failed for {0}: {1}", employeeId, ex); return Content(HttpStatusCode.InternalServerError, new { success = false, message = "The active employee list could not be retrieved." }); }
        }

        [HttpPost, Route("{operation}/{adminEmployeeId:int}/{targetEmployeeId:int}")]
        public IHttpActionResult ChangeEmployee(string operation, int adminEmployeeId, int targetEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The employee operation is not authorised.");
            if (adminEmployeeId <= 1 || targetEmployeeId <= 1 || adminEmployeeId == targetEmployeeId) return BadRequest("A valid different employee must be selected.");
            try
            {
                var dal = new clsEmployeeMaster(); int clientId = dal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || dal.GetEmployeeClientID(targetEmployeeId) != clientId) return NotFound();
                int affected;
                if (string.Equals(operation, "disable", StringComparison.OrdinalIgnoreCase)) affected = dal.SetEmployeeActiveStatusForClient(targetEmployeeId, clientId, false);
                else if (string.Equals(operation, "delete", StringComparison.OrdinalIgnoreCase)) affected = dal.DeleteEmployeeForClient(targetEmployeeId, clientId);
                else return BadRequest("Unsupported employee operation.");
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "No employee record was changed. It may already be disabled/deleted or may not belong to this organisation." });
                return Ok(new { success = true, message = operation.Equals("disable", StringComparison.OrdinalIgnoreCase) ? "Employee disabled successfully." : "Employee deleted successfully." });
            }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError("Employee {0} failed for {1}: {2}", operation, targetEmployeeId, ex); return Content(HttpStatusCode.Conflict, new { success = false, message = operation.Equals("delete", StringComparison.OrdinalIgnoreCase) ? "The employee could not be deleted. Related records or database relationships may prevent permanent deletion." : "The employee could not be disabled." }); }
        }

        private IHttpActionResult UnauthorizedResult(string message) => ResponseMessage(Request.CreateResponse(HttpStatusCode.Unauthorized, new { success = false, message }));
        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key") ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (string.IsNullOrWhiteSpace(configuredKey) || configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || string.IsNullOrWhiteSpace(suppliedKey)) return false;
            using (var sha = SHA256.Create()) { byte[] a = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey)); byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey)); int diff = a.Length ^ b.Length; for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i]; return diff == 0; }
        }
    }
}
