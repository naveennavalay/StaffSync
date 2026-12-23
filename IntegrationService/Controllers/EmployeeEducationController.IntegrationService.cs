using System;
using System.Configuration;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/employee-education")]
    public sealed class EmployeeEducationController : ApiController
    {
        [HttpGet]
        [Route("{adminEmployeeId:int}/{employeeId:int}")]
        public IHttpActionResult GetEducation(int adminEmployeeId, int employeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Unauthorized();
            if (adminEmployeeId <= 0 || employeeId <= 0) return BadRequest("A valid employee is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                int adminClientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                int employeeClientId = employeeDal.GetEmployeeClientID(employeeId);
                if (adminClientId <= 0 || employeeClientId <= 0 || adminClientId != employeeClientId) return NotFound();

                var items = new clsEduQalification().GetEduQualMasList();
                if (items == null) items = new System.Collections.Generic.List<ModelStaffSync.EduQualTitleModel>();
                return Ok(new { success = true, items = items.Where(x => x.IsActive && !x.IsDeleted).ToList() });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Education master retrieval failed for employee {0}: {1}", employeeId, ex);
                return InternalServerError();
            }
        }

        public sealed class EducationSelection
        {
            public int EducationId { get; set; }
            public int ExpertiseLevel { get; set; }
        }
        public sealed class SaveEducationRequest
        {
            public int EmployeeId { get; set; }
            public System.Collections.Generic.List<EducationSelection> SelectedEducation { get; set; }
        }

        [HttpPost]
        [Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult SaveEducation(int adminEmployeeId, [FromBody] SaveEducationRequest model)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Unauthorized();
            if (adminEmployeeId <= 0 || model == null || model.EmployeeId <= 0)
                return BadRequest("A valid employee is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                int adminClientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                int employeeClientId = employeeDal.GetEmployeeClientID(model.EmployeeId);
                if (adminClientId <= 0 || employeeClientId <= 0 || adminClientId != employeeClientId) return NotFound();

                var master = new clsEduQalification().GetEduQualMasList();
                if (master == null) master = new System.Collections.Generic.List<ModelStaffSync.EduQualTitleModel>();
                var validIds = new System.Collections.Generic.HashSet<int>(
                    master.Where(x => x.IsActive && !x.IsDeleted).Select(x => x.EduQualID));
                var selected = (model.SelectedEducation ?? new System.Collections.Generic.List<EducationSelection>())
                    .Where(x => x != null).GroupBy(x => x.EducationId).Select(x => x.First()).ToList();
                if (selected.Any(x => x.EducationId <= 0 || !validIds.Contains(x.EducationId)))
                    return BadRequest("One or more selected education qualifications are invalid.");

                var dal = new clsEmpEduQualMas();
                dal.DeleteEmpEduQualInfo(model.EmployeeId);
                foreach (var item in selected)
                {
                    int result = dal.InsertEmpEduQualInfo(model.EmployeeId, item.EducationId,
                        item.ExpertiseLevel > 0 ? item.ExpertiseLevel : 5);
                    if (result <= 0)
                        return Content(System.Net.HttpStatusCode.Conflict,
                            new { success = false, message = "Some education qualifications could not be saved. Please refresh and verify the employee record." });
                }
                return Ok(new { success = true, message = "Education information saved successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Education save failed for employee {0}: {1}", model.EmployeeId, ex);
                return Content(System.Net.HttpStatusCode.InternalServerError,
                    new { success = false, message = "Education information could not be saved. Please check the IntegrationService log." });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (string.IsNullOrWhiteSpace(configuredKey) || configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" ||
                string.IsNullOrWhiteSpace(suppliedKey)) return false;
            using (var sha = SHA256.Create())
            {
                byte[] expected = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey));
                byte[] actual = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey));
                int diff = expected.Length ^ actual.Length;
                for (int i = 0; i < expected.Length; i++) diff |= expected[i] ^ actual[i];
                return diff == 0;
            }
        }
    }
}
