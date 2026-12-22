using System;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Read-only tenant-scoped employee list for WebStaffSync Global Administrators.
    /// ClientID is resolved from the supplied authenticated employee record;
    /// no client identifier is accepted from the browser.
    /// </summary>
    [RoutePrefix("api/employee-management")]
    public sealed class EmployeeManagementController : ApiController
    {
        [HttpGet]
        [Route("active-employees/{employeeId:int}")]
        public IHttpActionResult GetActiveEmployees(int employeeId)
        {
            if (!IsTrustedWebStaffSyncRequest())
            {
                return ResponseMessage(Request.CreateResponse(
                    HttpStatusCode.Unauthorized,
                    new { success = false, message = "The employee list request is not authorised." }));
            }

            if (employeeId <= 0)
                return BadRequest("A valid employee identity is required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(employeeId);
                if (clientId <= 0)
                {
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "ClientID could not be resolved for the authenticated employee. Verify the employee's EmpMas record and active tenant database."
                    });
                }

                var employees = employeeDal.GetActiveEmployeesByClientID(clientId)
                               ?? new System.Collections.Generic.List<ModelStaffSync.ReportingManagerInfo>();

                return Ok(new { success = true, items = employees });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Active employee list retrieval failed for EmpID {0}: {1}", employeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "The active employee list could not be retrieved. Please check IntegrationService and DALStaffSync configuration."
                });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault()
                : null;

            if (string.IsNullOrWhiteSpace(configuredKey) ||
                configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" ||
                string.IsNullOrWhiteSpace(suppliedKey))
                return false;

            using (var sha = SHA256.Create())
            {
                byte[] expected = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey));
                byte[] actual = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey));
                int difference = expected.Length ^ actual.Length;
                for (int i = 0; i < expected.Length; i++)
                    difference |= expected[i] ^ actual[i];
                return difference == 0;
            }
        }
    }
}
