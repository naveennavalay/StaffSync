using System;
using System.Linq;
using System.Net;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>Employee photo save endpoint using the desktop StaffSync photo DAL.</summary>
    [RoutePrefix("api/employee-photo")]
    public sealed class EmployeePhotoController : ApiController
    {
        [HttpPost]
        [Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult Save(int adminEmployeeId, [FromBody] EmployeePhotoSaveRequest model)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The photo save request is not authorised." });
            if (adminEmployeeId <= 0 || model == null || model.EmployeeId <= 0)
                return BadRequest("A valid administrator and employee are required.");
            if (string.IsNullOrWhiteSpace(model.PhotoBase64) || string.IsNullOrWhiteSpace(model.ContentType))
                return BadRequest("Please select an employee photo.");
            if (!string.Equals(model.ContentType, "image/jpeg", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(model.ContentType, "image/png", StringComparison.OrdinalIgnoreCase))
                return BadRequest("Only JPG, JPEG and PNG images are supported.");

            byte[] photoBytes;
            try { photoBytes = Convert.FromBase64String(model.PhotoBase64); }
            catch (FormatException) { return BadRequest("The selected photo data is invalid."); }
            if (photoBytes.Length == 0 || photoBytes.Length > 5 * 1024 * 1024)
                return BadRequest("The employee photo must be greater than 0 bytes and no larger than 5 MB.");

            bool isJpeg = photoBytes.Length >= 3 && photoBytes[0] == 0xFF && photoBytes[1] == 0xD8 && photoBytes[2] == 0xFF;
            bool isPng = photoBytes.Length >= 8 && photoBytes[0] == 0x89 && photoBytes[1] == 0x50 &&
                photoBytes[2] == 0x4E && photoBytes[3] == 0x47 && photoBytes[4] == 0x0D &&
                photoBytes[5] == 0x0A && photoBytes[6] == 0x1A && photoBytes[7] == 0x0A;
            if ((!isJpeg && !isPng) ||
                (isJpeg && !string.Equals(model.ContentType, "image/jpeg", StringComparison.OrdinalIgnoreCase)) ||
                (isPng && !string.Equals(model.ContentType, "image/png", StringComparison.OrdinalIgnoreCase)))
                return BadRequest("The selected file is not a valid JPG or PNG image.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employeeDal.GetEmployeeClientID(model.EmployeeId) != clientId) return NotFound();
                var employee = employeeDal.GetSelectedEmployeeInfo(model.EmployeeId);
                if (employee == null || employee.EmpID != model.EmployeeId || !employee.IsActive)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The selected employee is not active or is unavailable." });

                // Desktop frmEmployeeMaster sequence: UpdatePhotoInfo first, InsertPhotoInfo if Update returns 0.
                var photoDal = new clsPhotoMas();
                int result = photoDal.UpdatePhotoInfo(model.EmployeeId, photoBytes);
                if (result == 0) result = photoDal.InsertPhotoInfo(model.EmployeeId, photoBytes);
                if (result <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The employee photo could not be saved to the database." });
                return Ok(new { success = true, message = "Employee photo saved successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Employee photo save failed for EmpID {0}: {1}", model.EmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Employee photo could not be saved. Please check the IntegrationService log." });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = System.Configuration.ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (string.IsNullOrWhiteSpace(configuredKey) || configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" ||
                string.IsNullOrWhiteSpace(suppliedKey)) return false;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] expected = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(configuredKey));
                byte[] actual = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(suppliedKey));
                int difference = expected.Length ^ actual.Length;
                for (int i = 0; i < expected.Length; i++) difference |= expected[i] ^ actual[i];
                return difference == 0;
            }
        }
    }

    public sealed class EmployeePhotoSaveRequest
    {
        public int EmployeeId { get; set; }
        public string PhotoBase64 { get; set; }
        public string ContentType { get; set; }
    }
}
