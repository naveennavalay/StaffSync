using DALStaffSync;
using ModelStaffSync;
using System;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Configuration;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/skills-list-master-data-management")]
    public sealed class SkillsListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetSkills(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Skills List request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();

                // GetAllSkillList() returns all non-deleted skills, including inactive entries.
                var skills = new clsSkillsMas().GetAllSkillList()
                    .OrderBy(x => x.SkillTitle)
                    .ToList();

                return Ok(new
                {
                    success = true,
                    items = skills,
                    totalSkills = skills.Count,
                    activeSkills = skills.Count(x => x.IsActive),
                    inactiveSkills = skills.Count(x => !x.IsActive)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Skills list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Skill information could not be retrieved." });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult CreateSkill(int adminEmployeeId, SkillCreateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The skill creation request is not authorised.");
            if (adminEmployeeId <= 0 || input == null) return BadRequest("A valid administrator and skill details are required.");

            string title = (input.SkillTitle ?? String.Empty).Trim();
            string initial = (input.SkillInitial ?? String.Empty).Trim().ToUpperInvariant();
            if (String.IsNullOrWhiteSpace(title) || String.IsNullOrWhiteSpace(initial))
                return BadRequest("Skill Title and Skill Initial are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                var dal = new clsSkillsMas();
                var current = dal.GetAllSkillList();
                if (current.Any(x => String.Equals((x.SkillTitle ?? "").Trim(), title, StringComparison.OrdinalIgnoreCase)))
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A skill with this title already exists." });

                int insertedId = dal.InsertSkill(String.Empty, title, initial, input.IsActive, false);
                if (insertedId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The skill record could not be created." });

                var insertedSkill = dal.GetAllSkillList().FirstOrDefault(x => x.SkillID == insertedId);
                return Ok(new
                {
                    success = true,
                    message = "Skill created successfully.",
                    skillId = insertedId,
                    skillCode = insertedSkill?.SkillCode
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Skill creation failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The skill could not be created. Please verify the details and try again." });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateSkill(int adminEmployeeId, SkillUpdateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The skill update request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.SkillID <= 0) return BadRequest("A valid skill is required.");

            string title = (input.SkillTitle ?? String.Empty).Trim();
            string initial = (input.SkillInitial ?? String.Empty).Trim().ToUpperInvariant();
            if (String.IsNullOrWhiteSpace(title) || String.IsNullOrWhiteSpace(initial))
                return BadRequest("Skill Title and Skill Initial are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                var dal = new clsSkillsMas();
                var currentSkills = dal.GetAllSkillList();
                var current = currentSkills.FirstOrDefault(x => x.SkillID == input.SkillID);
                if (current == null) return NotFound();
                if (currentSkills.Any(x => x.SkillID != input.SkillID &&
                    String.Equals((x.SkillTitle ?? "").Trim(), title, StringComparison.OrdinalIgnoreCase)))
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A skill with this title already exists." });

                int affected = dal.UpdateSkill(input.SkillID, current.SkillCode, title, initial, input.IsActive, false);
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The skill was not updated." });
                return Ok(new { success = true, message = "Skill updated successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Skill update failed for {0}: {1}", input.SkillID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The skill could not be updated." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateSkillStatus(int adminEmployeeId, SkillStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The skill status request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.SkillID <= 0) return BadRequest("A valid skill is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                var dal = new clsSkillsMas();
                var current = dal.GetAllSkillList().FirstOrDefault(x => x.SkillID == input.SkillID);
                if (current == null) return NotFound();

                int affected = dal.UpdateSkill(input.SkillID, current.SkillCode,
                    current.SkillTitle, current.SkillInitial, input.IsActive, false);
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The skill status could not be updated." });
                return Ok(new { success = true, message = input.IsActive ? "Skill enabled successfully." : "Skill disabled successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Skill status update failed for {0}: {1}", input.SkillID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The skill status could not be updated." });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult DeleteSkill(int adminEmployeeId, SkillIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The skill delete request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.SkillID <= 0) return BadRequest("A valid skill is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                bool exists = new clsSkillsMas().GetAllSkillList().Any(x => x.SkillID == input.SkillID);
                if (!exists) return NotFound();

                // Matches the supplied desktop Skills Master, which hard-deletes the selected row.
                int affected = new clsSkillsMas().DeleteSkill(input.SkillID);
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The skill could not be deleted." });
                return Ok(new { success = true, message = "Skill deleted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Skill deletion failed for {0}: {1}", input.SkillID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The skill could not be deleted." });
            }
        }

        public sealed class SkillCreateRequest
        {
            public string SkillTitle { get; set; }
            public string SkillInitial { get; set; }
            public bool IsActive { get; set; }
        }
        public sealed class SkillUpdateRequest
        {
            public int SkillID { get; set; }
            public string SkillTitle { get; set; }
            public string SkillInitial { get; set; }
            public bool IsActive { get; set; }
        }
        public sealed class SkillStatusRequest
        {
            public int SkillID { get; set; }
            public bool IsActive { get; set; }
        }
        public sealed class SkillIdRequest { public int SkillID { get; set; } }

        private IHttpActionResult UnauthorizedResult(string message)
        {
            return Content(HttpStatusCode.Unauthorized, new { success = false, message });
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (String.IsNullOrWhiteSpace(configuredKey) ||
                configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" ||
                String.IsNullOrWhiteSpace(suppliedKey)) return false;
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
}
