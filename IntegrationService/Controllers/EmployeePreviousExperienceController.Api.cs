using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/employee-previous-experience")]
    public sealed class EmployeePreviousExperienceController : ApiController
    {
        [HttpGet, Route("companies")]
        public IHttpActionResult GetCompanies()
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." });
            try
            {
                var rows = new clsEmpWorkExperienceInfo().GetWorkExpDefaultList();
                return Ok(new { success = true, data = rows });
            }
            catch
            {
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Company information could not be retrieved." });
            }
        }

        [HttpPost, Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult Save(int adminEmployeeId, [FromBody] PreviousExperienceSaveRequest model)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The save request is not authorised." });
            if (adminEmployeeId <= 0 || model == null || model.EmployeeId <= 0)
                return BadRequest("A valid administrator and employee are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employeeDal.GetEmployeeClientID(model.EmployeeId) != clientId)
                    return NotFound();

                DateTime startDate, endDate;
                if (!DateTime.TryParseExact(model.StartDate, new[] { "yyyy-MM-dd", "dd-MMM-yyyy" },
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out startDate) ||
                    !DateTime.TryParseExact(model.EndDate, new[] { "yyyy-MM-dd", "dd-MMM-yyyy" },
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out endDate))
                    return BadRequest("Please enter valid Start Date and End Date.");
                if (startDate.Date > DateTime.Today || endDate.Date > DateTime.Today)
                    return BadRequest("Dates cannot be greater than today.");
                if (endDate.Date < startDate.Date)
                    return BadRequest("End Date cannot be earlier than Start Date.");
                if (model.LastCompanyInfoId <= 0 || string.IsNullOrWhiteSpace(model.Comments))
                    return BadRequest("Please select a company and enter More Details.");

                var dal = new clsEmpWorkExperienceInfo();
                int result = model.LastCompId > 0
                    ? dal.UpdatetEmpWorkExpInfo(model.LastCompId, model.EmployeeId, model.LastCompanyInfoId,
                        startDate, endDate, model.Comments.Trim())
                    : dal.InsertEmpWorkExpInfo(model.EmployeeId, model.LastCompanyInfoId,
                        startDate, endDate, model.Comments.Trim());

                if (result <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Previous experience could not be saved." });

                return Ok(new { success = true, message = "Previous experience saved successfully." });
            }
            catch
            {
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Previous experience could not be saved." });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = System.Configuration.ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (string.IsNullOrWhiteSpace(configuredKey) ||
                configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" ||
                string.IsNullOrWhiteSpace(suppliedKey)) return false;
            using (var sha = SHA256.Create())
            {
                byte[] a = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey));
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey));
                int diff = a.Length ^ b.Length;
                for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
                return diff == 0;
            }
        }
    }

    public sealed class PreviousExperienceSaveRequest
    {
        public int EmployeeId { get; set; }
        public int LastCompId { get; set; }
        public int LastCompanyInfoId { get; set; }
        public string StartDate { get; set; }
        public string EndDate { get; set; }
        public string Comments { get; set; }
    }
}
