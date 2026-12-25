using DALStaffSync;
using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/relationship-master-data")]
    public sealed class RelationshipMasterDataManagementController : ApiController
    {
        [HttpGet, Route("relationships/{adminEmployeeId:int}")]
        public IHttpActionResult GetRelationships(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The relationship master-data request is not authorised.");
            if (adminEmployeeId <= 0)
                return BadRequest("A valid administrator identity is required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "Client information could not be resolved." });

                var relationshipDal = new clsRelationship();
                DataTable table = relationshipDal.GetRelationshipList() ?? new DataTable();

                var items = table.Rows.Cast<DataRow>()
                    .Select(row => new
                    {
                        RelationshipID = Convert.ToInt32(row["RelationshipID"]),
                        RelationshipCode = Convert.ToString(row["RelationshipCode"]) ?? string.Empty,
                        RelationshipTitle = Convert.ToString(row["RelationshipTitle"]) ?? string.Empty,
                        RelationshipInitial = Convert.ToString(row["RelationshipInitial"]) ?? string.Empty,
                        IsActive = row["IsActive"] != DBNull.Value && Convert.ToBoolean(row["IsActive"]),
                        IsDeleted = row["IsDeleted"] != DBNull.Value && Convert.ToBoolean(row["IsDeleted"])
                    })
                    .Where(x => !x.IsDeleted)
                    .OrderBy(x => x.RelationshipTitle)
                    .ToList();

                return Ok(new
                {
                    success = true,
                    items,
                    totalRelationships = items.Count,
                    activeRelationships = items.Count(x => x.IsActive),
                    inactiveRelationships = items.Count(x => !x.IsActive)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Relationship list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Relationship information could not be retrieved." });
            }
        }

        [HttpPost, Route("relationships/create/{adminEmployeeId:int}")]
        public IHttpActionResult CreateRelationship(int adminEmployeeId, RelationshipCreateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The relationship creation request is not authorised.");
            if (adminEmployeeId <= 0 || input == null)
                return BadRequest("A valid administrator and relationship details are required.");

            string title = (input.RelationshipTitle ?? string.Empty).Trim();
            string initial = (input.RelationshipInitial ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(initial))
                return BadRequest("Relationship Title and Relationship Initial are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "Client information could not be resolved." });

                var relationshipDal = new clsRelationship();
                if (relationshipDal.GetRelationshipTitleByTitle(title) > 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "A relationship with this title already exists." });

                var sequence = new clsGenFunc().getMaxRowCount("RelationshipMas", "RelationshipID");
                if (sequence == null || sequence.Data <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "Relationship Code could not be generated." });

                // The existing desktop form/database method uses STT-####.
                string relationshipCode = "STT-" + sequence.Data.ToString().PadLeft(4, '0');

                int insertedId = relationshipDal.InsertRelationship(
                    relationshipCode, title, initial, true, false);

                if (insertedId <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The relationship record could not be created." });

                return Ok(new
                {
                    success = true,
                    message = "Relationship created successfully.",
                    relationshipId = insertedId,
                    relationshipCode
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Relationship creation failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The relationship could not be created. Please verify the details and try again." });
            }
        }

        [HttpPost, Route("relationships/update/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateRelationship(int adminEmployeeId, RelationshipUpdateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The relationship update request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.RelationshipID <= 0)
                return BadRequest("A valid relationship is required.");
            if (string.IsNullOrWhiteSpace(input.RelationshipCode) ||
                string.IsNullOrWhiteSpace(input.RelationshipTitle) ||
                string.IsNullOrWhiteSpace(input.RelationshipInitial))
                return BadRequest("Relationship Code, Title and Initial are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var relationshipDal = new clsRelationship();
                DataTable table = relationshipDal.GetRelationshipList() ?? new DataTable();
                DataRow current = table.Rows.Cast<DataRow>()
                    .FirstOrDefault(row =>
                        Convert.ToInt32(row["RelationshipID"]) == input.RelationshipID &&
                        (row["IsDeleted"] == DBNull.Value || !Convert.ToBoolean(row["IsDeleted"])));

                if (current == null)
                    return NotFound();

                int affected = relationshipDal.UpdateRelationship(
                    input.RelationshipID,
                    input.RelationshipCode.Trim(),
                    input.RelationshipTitle.Trim(),
                    input.RelationshipInitial.Trim().ToUpperInvariant(),
                    current["IsActive"] != DBNull.Value && Convert.ToBoolean(current["IsActive"]),
                    false);

                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The relationship was not updated." });

                return Ok(new { success = true, message = "Relationship updated successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Relationship update failed for {0}: {1}", input.RelationshipID, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The relationship could not be updated." });
            }
        }

        [HttpPost, Route("relationships/status/{adminEmployeeId:int}")]
        public IHttpActionResult SetRelationshipStatus(int adminEmployeeId, RelationshipStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The relationship status request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.RelationshipID <= 0)
                return BadRequest("A valid relationship is required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var relationshipDal = new clsRelationship();
                DataTable table = relationshipDal.GetRelationshipList() ?? new DataTable();
                DataRow current = table.Rows.Cast<DataRow>()
                    .FirstOrDefault(row =>
                        Convert.ToInt32(row["RelationshipID"]) == input.RelationshipID &&
                        (row["IsDeleted"] == DBNull.Value || !Convert.ToBoolean(row["IsDeleted"])));

                if (current == null)
                    return NotFound();

                bool isActive = input.IsActive;
                int affected = relationshipDal.UpdateRelationship(
                    input.RelationshipID,
                    Convert.ToString(current["RelationshipCode"]) ?? string.Empty,
                    Convert.ToString(current["RelationshipTitle"]) ?? string.Empty,
                    Convert.ToString(current["RelationshipInitial"]) ?? string.Empty,
                    isActive,
                    false);

                string action = isActive ? "enabled" : "disabled";
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The relationship could not be " + action + "." });

                return Ok(new { success = true, message = "Relationship " + action + " successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Relationship status update failed for {0} (IsActive: {1}): {2}",
                    input.RelationshipID, input.IsActive, ex);
                return Content(HttpStatusCode.Conflict,
                    new
                    {
                        success = false,
                        message = input.IsActive
                            ? "The relationship could not be enabled."
                            : "The relationship could not be disabled."
                    });
            }
        }

        [HttpPost, Route("relationships/delete/{adminEmployeeId:int}")]
        public IHttpActionResult DeleteRelationship(int adminEmployeeId, RelationshipIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The relationship delete request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.RelationshipID <= 0)
                return BadRequest("A valid relationship is required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var relationshipDal = new clsRelationship();
                DataTable table = relationshipDal.GetRelationshipList() ?? new DataTable();
                DataRow current = table.Rows.Cast<DataRow>()
                    .FirstOrDefault(row =>
                        Convert.ToInt32(row["RelationshipID"]) == input.RelationshipID &&
                        (row["IsDeleted"] == DBNull.Value || !Convert.ToBoolean(row["IsDeleted"])));

                if (current == null)
                    return NotFound();

                // WebStaffSync uses soft delete. Keep the legacy hard-delete DAL method
                // available for existing desktop workflows.
                int affected = relationshipDal.UpdateRelationship(
                    input.RelationshipID,
                    Convert.ToString(current["RelationshipCode"]) ?? string.Empty,
                    Convert.ToString(current["RelationshipTitle"]) ?? string.Empty,
                    Convert.ToString(current["RelationshipInitial"]) ?? string.Empty,
                    false,
                    true);

                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The relationship could not be deleted." });

                return Ok(new { success = true, message = "Relationship deleted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Relationship soft-delete failed for {0}: {1}", input.RelationshipID, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The relationship could not be deleted." });
            }
        }

        public sealed class RelationshipCreateRequest
        {
            public string RelationshipTitle { get; set; }
            public string RelationshipInitial { get; set; }
        }

        public sealed class RelationshipUpdateRequest
        {
            public int RelationshipID { get; set; }
            public string RelationshipCode { get; set; }
            public string RelationshipTitle { get; set; }
            public string RelationshipInitial { get; set; }
        }

        public sealed class RelationshipStatusRequest
        {
            public int RelationshipID { get; set; }
            public bool IsActive { get; set; }
        }

        public sealed class RelationshipIdRequest
        {
            public int RelationshipID { get; set; }
        }

        private IHttpActionResult UnauthorizedResult(string message)
        {
            return Content(HttpStatusCode.Unauthorized,
                new { success = false, message });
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
                byte[] a = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey));
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey));
                int diff = a.Length ^ b.Length;
                for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
                return diff == 0;
            }
        }
    }
}
