using System;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>Read-only organisation chart for the authenticated employee.</summary>
    [RoutePrefix("api/employee-organisation-chart")]
    public sealed class EmployeeOrganisationChartController : ApiController
    {
        private const string ApiKeyHeader = "X-StaffSync-Profile-Key";

        [HttpGet]
        [Route("{employeeId:int}")]
        public IHttpActionResult Get(int employeeId)
        {
            if (employeeId <= 0)
                return Content(HttpStatusCode.BadRequest, new { success = false, message = "A valid employee is required." });
            if (!IsTrustedRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." });

            try
            {
                var result = new clsOrganisationChart().GetForEmployee(employeeId);
                if (result == null || !result.Success || result.CurrentEmployee == null)
                    return Content(HttpStatusCode.NotFound, new { success = false, message = "Employee organisation information was not found." });

                return Ok(new
                {
                    success = true,
                    reportingManager = result.ReportingManager,
                    currentEmployee = result.CurrentEmployee,
                    directReports = result.DirectReports
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Organisation chart lookup failed for employee {0}: {1}", employeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Organisation chart information could not be loaded." });
            }
        }

        private bool IsTrustedRequest()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            if (string.IsNullOrWhiteSpace(expected)) return false;
            System.Collections.Generic.IEnumerable<string> values;
            if (!Request.Headers.TryGetValues(ApiKeyHeader, out values)) return false;
            string supplied = values.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(supplied) || supplied.Length != expected.Length) return false;
            int difference = 0;
            for (int i = 0; i < expected.Length; i++) difference |= expected[i] ^ supplied[i];
            return difference == 0;
        }
    }
}
