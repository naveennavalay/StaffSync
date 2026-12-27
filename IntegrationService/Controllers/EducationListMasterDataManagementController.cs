using DALStaffSync;
using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    public sealed class EducationSaveRequest
    {
        public int EduQualID { get; set; }
        public string EduQualTitle { get; set; }
        public string EduQualInitial { get; set; }
        public bool IsActive { get; set; }
    }
    public sealed class EducationStatusRequest { public int EduQualID { get; set; } public bool IsActive { get; set; } }
    public sealed class EducationIdRequest { public int EduQualID { get; set; } }

    [RoutePrefix("api/education-list-master-data-management")]
    public sealed class EducationListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetList(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Education List request is not authorised." });
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                var dal = new clsEduQalification();
                var qualifications = dal.GetEduQualMasList() ?? new List<EduQualTitleModel>();
                qualifications = qualifications
                    .Where(x => x != null && !x.IsDeleted)
                    .OrderBy(x => x.EduQualID)
                    .ToList();

                // EmployeeCount is returned per qualification because the Education card
                // displays the number of employee education records linked to that qualification.
                var items = qualifications.Select(x => new
                {
                    x.EduQualID,
                    x.EduQualCode,
                    x.EduQualTitle,
                    x.EduQualInitial,
                    x.IsActive,
                    x.IsDeleted,
                    EmployeeCount = dal.GetEmployeeCountByEduQualID(x.EduQualID)
                }).ToList();

                return Ok(new
                {
                    success = true,
                    items,
                    totalEducations = items.Count,
                    activeEducations = items.Count(x => x.IsActive),
                    inactiveEducations = items.Count(x => !x.IsActive)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Education List retrieval failed: {0}", ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Education List could not be loaded." });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult Create(int adminEmployeeId, EducationSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Education create request is not authorised." });
            if (adminEmployeeId <= 0 || input == null) return BadRequest("A valid Education record is required.");
            string validation = Validate(input);
            if (validation != null) return BadRequest(validation);
            try
            {
                var dal = new clsEduQalification();
                if (dal.GetEduQualByTitle(input.EduQualTitle.Trim()) > 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "An Education record with this title already exists." });
                int id = dal.InsertEduQual("", input.EduQualTitle.Trim(), input.EduQualInitial.Trim(), input.IsActive, false);
                if (id <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Education record could not be created." });
                return Ok(new { success = true, message = "Education record created successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Education create failed: {0}", ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Education record could not be created." });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult Update(int adminEmployeeId, EducationSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Education update request is not authorised." });
            if (adminEmployeeId <= 0 || input == null || input.EduQualID <= 0) return BadRequest("A valid Education record is required.");
            string validation = Validate(input);
            if (validation != null) return BadRequest(validation);
            try
            {
                var dal = new clsEduQalification();
                var current = (dal.GetEduQualMasList() ?? new List<EduQualTitleModel>()).FirstOrDefault(x => x.EduQualID == input.EduQualID && !x.IsDeleted);
                if (current == null) return NotFound();
                int duplicate = dal.GetEduQualByTitle(input.EduQualTitle.Trim());
                if (duplicate > 0 && duplicate != input.EduQualID)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "An Education record with this title already exists." });
                int affected = dal.UpdateEduQual(input.EduQualID, current.EduQualCode, input.EduQualTitle.Trim(), input.EduQualInitial.Trim(), input.IsActive, false);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Education record could not be updated." });
                return Ok(new { success = true, message = "Education record updated successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Education update failed for {0}: {1}", input.EduQualID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Education record could not be updated." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStatus(int adminEmployeeId, EducationStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Education status request is not authorised." });
            if (adminEmployeeId <= 0 || input == null || input.EduQualID <= 0) return BadRequest("A valid Education record is required.");
            try
            {
                var dal = new clsEduQalification();
                var current = (dal.GetEduQualMasList() ?? new List<EduQualTitleModel>()).FirstOrDefault(x => x.EduQualID == input.EduQualID && !x.IsDeleted);
                if (current == null) return NotFound();
                int affected = dal.UpdateEduQual(current.EduQualID, current.EduQualCode, current.EduQualTitle, current.EduQualInitial, input.IsActive, false);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Education status could not be updated." });
                return Ok(new { success = true, message = input.IsActive ? "Education enabled successfully." : "Education disabled successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Education status update failed for {0}: {1}", input.EduQualID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Education status could not be updated." });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult Delete(int adminEmployeeId, EducationIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Education delete request is not authorised." });
            if (adminEmployeeId <= 0 || input == null || input.EduQualID <= 0) return BadRequest("A valid Education record is required.");
            try
            {
                var dal = new clsEduQalification();
                var current = (dal.GetEduQualMasList() ?? new List<EduQualTitleModel>()).FirstOrDefault(x => x.EduQualID == input.EduQualID && !x.IsDeleted);
                if (current == null) return NotFound();
                int employeeCount = dal.GetEmployeeCountByEduQualID(input.EduQualID);
                if (employeeCount > 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "This Education qualification is used by employee records and cannot be deleted. Disable it instead." });
                int affected = dal.DeleteEduQual(input.EduQualID);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Education record could not be deleted." });
                return Ok(new { success = true, message = "Education record deleted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Education delete failed for {0}: {1}", input.EduQualID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Education record could not be deleted." });
            }
        }

        private static string Validate(EducationSaveRequest input)
        {
            if (String.IsNullOrWhiteSpace(input.EduQualTitle)) return "Qualification Title is required.";
            if (String.IsNullOrWhiteSpace(input.EduQualInitial)) return "Qualification Initial is required.";
            if (input.EduQualTitle.Trim().Length > 255) return "Qualification Title cannot exceed 255 characters.";
            if (input.EduQualInitial.Trim().Length > 255) return "Qualification Initial cannot exceed 255 characters.";
            return null;
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key") ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (String.IsNullOrWhiteSpace(configuredKey) || configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || String.IsNullOrWhiteSpace(suppliedKey)) return false;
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
