using DALStaffSync;
using ModelStaffSync;
using System;
using System.Data;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Configuration;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/countries-list-master-data-management")]
    public sealed class CountriesListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetCountries(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Countries List request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();

                var countryDal = new clsCountries();
                DataTable table = countryDal.GetCountryList();
                var items = table.AsEnumerable().Select(row => new
                {
                    CountryID = Convert.ToInt32(row["CountryID"]),
                    CountryCode = Convert.ToString(row["CountryCode"]),
                    CountryTitle = Convert.ToString(row["CountryTitle"]),
                    CountryInitial = Convert.ToString(row["CountryInitial"]),
                    IsActive = row["IsActive"] != DBNull.Value && Convert.ToBoolean(row["IsActive"]),
                    IsDeleted = row["IsDeleted"] != DBNull.Value && Convert.ToBoolean(row["IsDeleted"])
                }).OrderBy(x => x.CountryTitle).ToList();

                return Ok(new
                {
                    success = true,
                    items,
                    totalCountries = items.Count,
                    activeCountries = items.Count(x => x.IsActive),
                    inactiveCountries = items.Count(x => !x.IsActive)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Countries list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Country information could not be retrieved." });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult CreateCountry(int adminEmployeeId, CountryCreateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The country creation request is not authorised.");
            if (adminEmployeeId <= 0 || input == null) return BadRequest("A valid administrator and country details are required.");
            string title = (input.CountryTitle ?? String.Empty).Trim();
            string initial = (input.CountryInitial ?? String.Empty).Trim().ToUpperInvariant();
            if (String.IsNullOrWhiteSpace(title) || String.IsNullOrWhiteSpace(initial))
                return BadRequest("Country Title and Country Initial are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                var dal = new clsCountries();
                var current = dal.GetCountryList();
                bool duplicate = current.AsEnumerable().Any(r =>
                    String.Equals(Convert.ToString(r["CountryTitle"]).Trim(), title, StringComparison.OrdinalIgnoreCase));
                if (duplicate)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A country with this title already exists." });

                // InsertCountry generates CountryCode as CON-#### and returns the inserted CountryID.
                int insertedId = dal.InsertCountry(String.Empty, title, initial, input.IsActive, false);
                if (insertedId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The country record could not be created." });
                return Ok(new
                {
                    success = true,
                    message = "Country created successfully.",
                    countryId = insertedId,
                    countryCode = "CON-" + insertedId.ToString().PadLeft(4, '0')
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Country creation failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The country could not be created. Please verify the details and try again." });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateCountry(int adminEmployeeId, CountryUpdateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The country update request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.CountryID <= 0) return BadRequest("A valid country is required.");
            string title = (input.CountryTitle ?? String.Empty).Trim();
            string initial = (input.CountryInitial ?? String.Empty).Trim().ToUpperInvariant();
            if (String.IsNullOrWhiteSpace(title) || String.IsNullOrWhiteSpace(initial))
                return BadRequest("Country Title and Country Initial are required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                var dal = new clsCountries();
                var rows = dal.GetCountryList();
                var current = rows.AsEnumerable().FirstOrDefault(r => Convert.ToInt32(r["CountryID"]) == input.CountryID);
                if (current == null) return NotFound();
                bool duplicate = rows.AsEnumerable().Any(r =>
                    Convert.ToInt32(r["CountryID"]) != input.CountryID &&
                    String.Equals(Convert.ToString(r["CountryTitle"]).Trim(), title, StringComparison.OrdinalIgnoreCase));
                if (duplicate)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A country with this title already exists." });

                string code = Convert.ToString(current["CountryCode"]);
                int affected = dal.UpdateCountry(input.CountryID, code, title, initial,
                    current["IsActive"] != DBNull.Value && Convert.ToBoolean(current["IsActive"]), false);
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The country was not updated." });
                return Ok(new { success = true, message = "Country updated successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Country update failed for {0}: {1}", input.CountryID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The country could not be updated." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateCountryStatus(int adminEmployeeId, CountryStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The country status request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.CountryID <= 0) return BadRequest("A valid country is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                var dal = new clsCountries();
                var current = dal.GetCountryList().AsEnumerable()
                    .FirstOrDefault(r => Convert.ToInt32(r["CountryID"]) == input.CountryID);
                if (current == null) return NotFound();
                int affected = dal.UpdateCountry(input.CountryID,
                    Convert.ToString(current["CountryCode"]),
                    Convert.ToString(current["CountryTitle"]),
                    Convert.ToString(current["CountryInitial"]),
                    input.IsActive, false);
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The country status could not be updated." });
                return Ok(new { success = true, message = input.IsActive ? "Country enabled successfully." : "Country disabled successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Country status update failed for {0}: {1}", input.CountryID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The country status could not be updated." });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult DeleteCountry(int adminEmployeeId, CountryIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The country delete request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.CountryID <= 0) return BadRequest("A valid country is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                var dal = new clsCountries();
                bool exists = dal.GetCountryList().AsEnumerable()
                    .Any(r => Convert.ToInt32(r["CountryID"]) == input.CountryID);
                if (!exists) return NotFound();

                // The supplied desktop Country Master calls DeleteCountry(), which hard-deletes the row.
                int affected = dal.DeleteCountry(input.CountryID);
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The country could not be deleted." });
                return Ok(new { success = true, message = "Country deleted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Country deletion failed for {0}: {1}", input.CountryID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The country could not be deleted." });
            }
        }

        public sealed class CountryCreateRequest
        {
            public string CountryTitle { get; set; }
            public string CountryInitial { get; set; }
            public bool IsActive { get; set; }
        }
        public sealed class CountryUpdateRequest
        {
            public int CountryID { get; set; }
            public string CountryTitle { get; set; }
            public string CountryInitial { get; set; }
            public bool IsActive { get; set; }
        }
        public sealed class CountryStatusRequest
        {
            public int CountryID { get; set; }
            public bool IsActive { get; set; }
        }
        public sealed class CountryIdRequest { public int CountryID { get; set; } }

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
