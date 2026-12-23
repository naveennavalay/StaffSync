using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;
using DALStaffSync;
using ModelStaffSync;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/employee-skills")]
    public sealed class EmployeeSkillsController : ApiController
    {
        public sealed class SelectedSkillInput
        {
            public int SkillId { get; set; }
            public int ExpertiseLevel { get; set; }
        }

        public sealed class SaveSkillsInput
        {
            public int EmployeeId { get; set; }
            public List<SelectedSkillInput> SelectedSkills { get; set; }
        }

        [HttpGet, Route("{adminEmployeeId:int}/{employeeId:int}")]
        public IHttpActionResult GetSkills(int adminEmployeeId, int employeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Unauthorized();
            if (adminEmployeeId <= 0 || employeeId <= 0) return BadRequest("A valid employee is required.");

            try
            {
                var employees = new clsEmployeeMaster();
                int clientId = employees.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employees.GetEmployeeClientID(employeeId) != clientId) return NotFound();

                var skills = new DALStaffSync.clsSkillsMas().GetSkillList() ?? new List<SkillModel>();
                return Ok(new { success = true, items = skills.Select(x => new { x.SkillID, x.SkillTitle }).ToList() });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Employee skill list failed for {0}: {1}", employeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "The skill master list could not be retrieved." });
            }
        }

        [HttpPost, Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult SaveSkills(int adminEmployeeId, [FromBody] SaveSkillsInput input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Unauthorized();
            if (adminEmployeeId <= 0 || input == null || input.EmployeeId <= 0)
                return BadRequest("A valid employee is required.");

            try
            {
                var employees = new clsEmployeeMaster();
                int clientId = employees.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employees.GetEmployeeClientID(input.EmployeeId) != clientId) return NotFound();

                var master = new DALStaffSync.clsSkillsMas().GetSkillList() ?? new List<SkillModel>();
                var validIds = new HashSet<int>(master.Select(x => x.SkillID));
                var selected = (input.SelectedSkills ?? new List<SelectedSkillInput>())
                    .Where(x => x != null && x.SkillId > 0 && validIds.Contains(x.SkillId))
                    .GroupBy(x => x.SkillId).Select(g => g.First()).ToList();
                if ((input.SelectedSkills ?? new List<SelectedSkillInput>()).Any(x => x == null || x.SkillId <= 0 || !validIds.Contains(x.SkillId)))
                    return BadRequest("One or more selected skills are invalid.");

                var dal = new clsEmpSkillsMas();
                var existing = dal.GetSkillsListInfo(input.EmployeeId);
                var expertiseBySkill = new Dictionary<int, int>();
                if (existing != null)
                {
                    foreach (DataRow row in existing.Rows)
                    {
                        int skillId = Convert.ToInt32(row["SkillID"]);
                        int expertise = existing.Columns.Contains("ExpertiseLevel") && row["ExpertiseLevel"] != DBNull.Value
                            ? Convert.ToInt32(row["ExpertiseLevel"]) : 5;
                        expertiseBySkill[skillId] = expertise;
                    }
                }

                int deleted = dal.DeleteSkillsInfo(input.EmployeeId);
                foreach (var item in selected)
                {
                    int expertise = expertiseBySkill.ContainsKey(item.SkillId)
                        ? expertiseBySkill[item.SkillId]
                        : (item.ExpertiseLevel > 0 ? item.ExpertiseLevel : 5);
                    int inserted = dal.InsertEmpSkillsInfo(input.EmployeeId, item.SkillId, expertise);
                    if (inserted <= 0)
                        return Content(HttpStatusCode.Conflict, new { success = false, message = "Some employee skills could not be saved. Please verify the employee skill records." });
                }

                return Ok(new { success = true, message = "Employee skills saved successfully.", selectedCount = selected.Count });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Employee skill save failed for {0}: {1}", input.EmployeeId, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Employee skills could not be saved. Please verify the employee skill DAL and database records." });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (string.IsNullOrWhiteSpace(configuredKey) || configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || string.IsNullOrWhiteSpace(suppliedKey))
                return false;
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
