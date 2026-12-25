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
    [RoutePrefix("api/master-data-management")]
    public sealed class MasterDataManagementController : ApiController
    {
        [HttpGet, Route("departments/{adminEmployeeId:int}")]
        public IHttpActionResult GetDepartments(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The master-data request is not authorised.");
            if (adminEmployeeId <= 0)
                return BadRequest("A valid administrator identity is required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Client information could not be resolved." });

                var departmentDal = new clsDepartment();
                var departments = departmentDal.GetDepartmentList() ?? new List<DepartmentModel>();
                var employees = employeeDal.GetActiveEmployeesByClientID(clientId)
                    ?? new List<ReportingManagerInfo>();

                var items = departments
                    .Where(d => d != null && !d.IsDeleted)
                    .Select(d => new
                    {
                        d.DepartmentID,
                        d.DepCode,
                        d.DepartmentTitle,
                        d.DepartmentInitial,
                        d.IsActive,
                        d.IsDeleted,
                        EmployeeCount = employees.Count(e =>
                            e != null &&
                            string.Equals(
                                (e.DepartmentTitle ?? string.Empty).Trim(),
                                (d.DepartmentTitle ?? string.Empty).Trim(),
                                StringComparison.OrdinalIgnoreCase))
                    })
                    .OrderBy(x => x.DepartmentTitle)
                    .ToList();

                return Ok(new
                {
                    success = true,
                    items,
                    totalDepartments = items.Count,
                    activeDepartments = items.Count(x => x.IsActive),
                    employeesAllocated = items.Sum(x => x.EmployeeCount)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Department list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Department information could not be retrieved." });
            }
        }

        [HttpPost, Route("departments/create/{adminEmployeeId:int}")]
        public IHttpActionResult CreateDepartment(int adminEmployeeId, DepartmentCreateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The department creation request is not authorised.");

            if (adminEmployeeId <= 0 || input == null)
                return BadRequest("A valid administrator and department details are required.");

            string departmentTitle = (input.DepartmentTitle ?? String.Empty).Trim();
            string departmentInitial = (input.DepartmentInitial ?? String.Empty).Trim().ToUpperInvariant();

            if (String.IsNullOrWhiteSpace(departmentTitle) ||
                String.IsNullOrWhiteSpace(departmentInitial))
                return BadRequest("Department Title and Department Initial are required.");

            try
            {
                // Resolve the authenticated administrator to the active tenant.
                // Department master data itself is shared, matching GetDepartmentList().
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "Client information could not be resolved." });

                var departmentDal = new clsDepartment();

                // Prevent duplicate department titles (case-insensitive).
                int existingDepartmentId = departmentDal.GetDepartmentTitleByTitle(departmentTitle);
                if (existingDepartmentId > 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "A department with this title already exists." });

                // Follow the existing StaffSync master-code convention: DEP-####.
                // DepartmentID is the master table's sequence field.
                var sequence = new clsGenFunc().getMaxRowCount("DepMas", "DepartmentID");
                if (sequence == null || sequence.Data <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "Department Code could not be generated." });

                string departmentCode = "DEP-" + sequence.Data.ToString().PadLeft(4, '0');

                int insertedDepartmentId = departmentDal.InsertDepartment(
                    departmentCode,
                    departmentTitle,
                    departmentInitial,
                    true,
                    false);

                if (insertedDepartmentId <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The department record could not be created." });

                return Ok(new
                {
                    success = true,
                    message = "Department created successfully.",
                    departmentId = insertedDepartmentId,
                    depCode = departmentCode
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Department creation failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The department could not be created. Please verify the department details and try again." });
            }
        }

        [HttpPost, Route("departments/update/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateDepartment(int adminEmployeeId, DepartmentUpdateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The department update request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.DepartmentID <= 0)
                return BadRequest("A valid department is required.");
            if (String.IsNullOrWhiteSpace(input.DepCode) ||
                String.IsNullOrWhiteSpace(input.DepartmentTitle) ||
                String.IsNullOrWhiteSpace(input.DepartmentInitial))
                return BadRequest("Department Code, Title and Initial are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var departmentDal = new clsDepartment();
                var current = (departmentDal.GetDepartmentList() ?? new List<DepartmentModel>())
                    .FirstOrDefault(d => d != null && d.DepartmentID == input.DepartmentID && !d.IsDeleted);
                if (current == null)
                    return NotFound();

                int affected = departmentDal.UpdateDepartment(
                    current.DepartmentID,
                    input.DepCode.Trim(),
                    input.DepartmentTitle.Trim(),
                    input.DepartmentInitial.Trim().ToUpperInvariant(),
                    current.IsActive,
                    current.IsDeleted);

                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The department was not updated." });

                return Ok(new { success = true, message = "Department updated successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Department update failed for {0}: {1}", input.DepartmentID, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The department could not be updated." });
            }
        }

        [HttpPost, Route("departments/disable/{adminEmployeeId:int}")]
        public IHttpActionResult DisableDepartment(int adminEmployeeId, DepartmentIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The department operation is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.DepartmentID <= 0)
                return BadRequest("A valid department is required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var departmentDal = new clsDepartment();
                var current = (departmentDal.GetDepartmentList() ?? new List<DepartmentModel>())
                    .FirstOrDefault(d => d != null && d.DepartmentID == input.DepartmentID && !d.IsDeleted);
                if (current == null) return NotFound();

                int affected = departmentDal.UpdateDepartment(
                    current.DepartmentID, current.DepCode, current.DepartmentTitle,
                    current.DepartmentInitial, input.IsActive, current.IsDeleted);

                string actionMessage = input.IsActive
                    ? "enabled"
                    : "disabled";

                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The department could not be " + actionMessage + "." });

                return Ok(new
                {
                    success = true,
                    message = "Department " + actionMessage + " successfully."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Department status update failed for {0} (IsActive: {1}): {2}",
                    input.DepartmentID, input.IsActive, ex);

                return Content(HttpStatusCode.Conflict,
                    new
                    {
                        success = false,
                        message = input.IsActive
                            ? "The department could not be enabled."
                            : "The department could not be disabled."
                    });
            }
        }

        [HttpPost, Route("departments/delete/{adminEmployeeId:int}")]
        public IHttpActionResult DeleteDepartment(int adminEmployeeId, DepartmentIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The department operation is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.DepartmentID <= 0)
                return BadRequest("A valid department is required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var departmentDal = new clsDepartment();
                var current = (departmentDal.GetDepartmentList() ?? new List<DepartmentModel>())
                    .FirstOrDefault(d => d != null && d.DepartmentID == input.DepartmentID && !d.IsDeleted);
                if (current == null) return NotFound();

                // Preserve the UI's requested soft-delete behaviour. Do not call
                // the DAL hard-delete method because employees may reference this row.
                int affected = departmentDal.UpdateDepartment(
                    current.DepartmentID, current.DepCode, current.DepartmentTitle,
                    current.DepartmentInitial, false, true);

                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict,
                        new { success = false, message = "The department could not be deleted." });

                return Ok(new { success = true, message = "Department deleted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Department soft-delete failed for {0}: {1}", input.DepartmentID, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The department could not be deleted." });
            }
        }

        public sealed class DepartmentCreateRequest
        {
            public string DepartmentTitle { get; set; }
            public string DepartmentInitial { get; set; }
        }

        public sealed class DepartmentUpdateRequest
        {
            public int DepartmentID { get; set; }
            public string DepCode { get; set; }
            public string DepartmentTitle { get; set; }
            public string DepartmentInitial { get; set; }
        }

        public sealed class DepartmentIdRequest
        {
            public int DepartmentID { get; set; }
            public bool IsActive { get; set; }
        }

        private IHttpActionResult UnauthorizedResult(string message)
        {
            // Use ApiController.Content directly. This avoids relying on
            // HttpRequestMessage.CreateResponse extension availability.
            return Content(
                HttpStatusCode.Unauthorized,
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
