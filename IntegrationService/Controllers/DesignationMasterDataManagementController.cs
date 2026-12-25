using DALStaffSync;
using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/designation-master-data-management")]
    public sealed class DesignationMasterDataManagementController : ApiController
    {
        [HttpGet, Route("designations/{adminEmployeeId:int}")]
        public IHttpActionResult GetDesignations(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The designation request is not authorised.");
            if (adminEmployeeId <= 0)
                return BadRequest("A valid administrator identity is required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "Client information could not be resolved." });

                var designationDal = new clsDesignation();
                var designations = designationDal.GetAllDesignationList() ?? new List<DesignationModel>();
                var employees = employeeDal.GetActiveEmployeesByClientID(clientId)
                    ?? new List<ReportingManagerInfo>();

                var items = designations
                    .Where(d => d != null && !d.IsDeleted)
                    .Select(d => new
                    {
                        d.DesignationID,
                        d.DesignationCode,
                        d.DesignationTitle,
                        d.DesignationInitial,
                        d.IsActive,
                        d.IsDeleted,
                        EmployeeCount = employees.Count(e =>
                            e != null &&
                            string.Equals(
                                GetEmployeeDesignationTitle(e),
                                (d.DesignationTitle ?? string.Empty).Trim(),
                                StringComparison.OrdinalIgnoreCase))
                    })
                    .OrderBy(x => x.DesignationTitle)
                    .ToList();

                return Ok(new
                {
                    success = true,
                    items,
                    totalDesignations = items.Count,
                    activeDesignations = items.Count(x => x.IsActive),
                    inactiveDesignations = items.Count(x => !x.IsActive),
                    employeesAllocated = items.Sum(x => x.EmployeeCount)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Designation list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Designation information could not be retrieved." });
            }
        }

        [HttpPost, Route("designations/create/{adminEmployeeId:int}")]
        public IHttpActionResult CreateDesignation(int adminEmployeeId, DesignationCreateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The designation creation request is not authorised.");
            if (adminEmployeeId <= 0 || input == null)
                return BadRequest("A valid administrator and designation details are required.");

            string title = (input.DesignationTitle ?? string.Empty).Trim();
            string initial = (input.DesignationInitial ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(initial))
                return BadRequest("Designation Title and Designation Initial are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "Client information could not be resolved." });

                var designationDal = new clsDesignation();
                int existingId = designationDal.GetDesignationByTitle(title);
                if (existingId > 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "A designation with this title already exists." });

                // The existing dbStaffSync DAL generates DSG-#### from DesignationID.
                int insertedId = designationDal.InsertDesignation(string.Empty, title, initial, true, false);
                if (insertedId <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The designation record could not be created." });

                string designationCode = "DSG-" + insertedId.ToString().PadLeft(4, '0');
                return Ok(new
                {
                    success = true,
                    message = "Designation created successfully.",
                    designationId = insertedId,
                    designationCode
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Designation creation failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The designation could not be created. Please verify the details and try again." });
            }
        }

        [HttpPost, Route("designations/update/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateDesignation(int adminEmployeeId, DesignationUpdateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The designation update request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.DesignationID <= 0)
                return BadRequest("A valid designation is required.");
            if (string.IsNullOrWhiteSpace(input.DesignationCode) ||
                string.IsNullOrWhiteSpace(input.DesignationTitle) ||
                string.IsNullOrWhiteSpace(input.DesignationInitial))
                return BadRequest("Designation Code, Title and Initial are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var designationDal = new clsDesignation();
                var current = (designationDal.GetAllDesignationList() ?? new List<DesignationModel>())
                    .FirstOrDefault(d => d != null && d.DesignationID == input.DesignationID && !d.IsDeleted);
                if (current == null)
                    return NotFound();

                int duplicateId = designationDal.GetDesignationByTitle(input.DesignationTitle.Trim());
                if (duplicateId > 0 && duplicateId != input.DesignationID)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "A designation with this title already exists." });

                int affected = designationDal.UpdateDesignation(
                    current.DesignationID,
                    current.DesignationCode,
                    input.DesignationTitle.Trim(),
                    input.DesignationInitial.Trim().ToUpperInvariant(),
                    current.IsActive,
                    current.IsDeleted);

                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The designation was not updated." });

                return Ok(new { success = true, message = "Designation updated successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Designation update failed for {0}: {1}", input.DesignationID, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The designation could not be updated." });
            }
        }

        [HttpPost, Route("designations/status/{adminEmployeeId:int}")]
        public IHttpActionResult SetDesignationStatus(int adminEmployeeId, DesignationIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The designation operation is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.DesignationID <= 0)
                return BadRequest("A valid designation is required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var designationDal = new clsDesignation();
                var current = (designationDal.GetAllDesignationList() ?? new List<DesignationModel>())
                    .FirstOrDefault(d => d != null && d.DesignationID == input.DesignationID && !d.IsDeleted);
                if (current == null)
                    return NotFound();

                int affected = designationDal.UpdateDesignation(
                    current.DesignationID,
                    current.DesignationCode,
                    current.DesignationTitle,
                    current.DesignationInitial,
                    input.IsActive,
                    current.IsDeleted);

                string action = input.IsActive ? "enabled" : "disabled";
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The designation could not be " + action + "." });

                return Ok(new
                {
                    success = true,
                    message = "Designation " + action + " successfully."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Designation status update failed for {0} (IsActive: {1}): {2}",
                    input.DesignationID, input.IsActive, ex);
                return Content(HttpStatusCode.Conflict,
                    new
                    {
                        success = false,
                        message = input.IsActive
                            ? "The designation could not be enabled."
                            : "The designation could not be disabled."
                    });
            }
        }

        [HttpPost, Route("designations/delete/{adminEmployeeId:int}")]
        public IHttpActionResult DeleteDesignation(int adminEmployeeId, DesignationIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The designation operation is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.DesignationID <= 0)
                return BadRequest("A valid designation is required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var designationDal = new clsDesignation();
                var current = (designationDal.GetAllDesignationList() ?? new List<DesignationModel>())
                    .FirstOrDefault(d => d != null && d.DesignationID == input.DesignationID && !d.IsDeleted);
                if (current == null)
                    return NotFound();

                // Soft delete: retain the master row for historical employee references.
                int affected = designationDal.UpdateDesignation(
                    current.DesignationID,
                    current.DesignationCode,
                    current.DesignationTitle,
                    current.DesignationInitial,
                    false,
                    true);

                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The designation could not be deleted." });

                return Ok(new { success = true, message = "Designation deleted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Designation soft-delete failed for {0}: {1}", input.DesignationID, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The designation could not be deleted." });
            }
        }

        private static string GetEmployeeDesignationTitle(object employee)
        {
            if (employee == null) return string.Empty;

            // Reflection avoids coupling this controller to a particular employee DTO shape.
            PropertyInfo property = employee.GetType().GetProperty("DesignationTitle");
            return Convert.ToString(property?.GetValue(employee, null))?.Trim() ?? string.Empty;
        }

        public sealed class DesignationCreateRequest
        {
            public string DesignationTitle { get; set; }
            public string DesignationInitial { get; set; }
        }

        public sealed class DesignationUpdateRequest
        {
            public int DesignationID { get; set; }
            public string DesignationCode { get; set; }
            public string DesignationTitle { get; set; }
            public string DesignationInitial { get; set; }
        }

        public sealed class DesignationIdRequest
        {
            public int DesignationID { get; set; }
            public bool IsActive { get; set; }
        }

        private IHttpActionResult UnauthorizedResult(string message)
        {
            return Content(HttpStatusCode.Unauthorized, new { success = false, message });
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
