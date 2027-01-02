using DALStaffSync;
using ModelStaffSync;
using System;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/weekly-off-master-data")]
    public sealed class WeeklyOffListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("weekly-offs/{adminEmployeeId:int}")]
        public IHttpActionResult GetWeeklyOffs(int adminEmployeeId)
        {
            if (!Trusted()) return UnauthorizedResult("The Weekly Off request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");

            try
            {
                if (new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId) <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Client information could not be resolved." });

                var dal = new clsWeeklyOffInfo();
                DataTable table = dal.GetAllWeeklyOffProfiles() ?? new DataTable();
                var employeeCounts = dal.GetCurrentWeeklyOffEmployeeCounts();

                var items = table.Rows.Cast<DataRow>()
                 .Select(row =>
                 {
                     int profileId = Convert.ToInt32(row["WklyOffMasID"]);
                     var details = dal.getWeeklyOffDetailsInfo(profileId)
             ?? new System.Collections.Generic.List<WklyOffProfileDetailsInfo>();

                     int[] selectedDays = details
             .Select(detail => detail.WklyOffDay)
             .Where(day => day >= 1 && day <= 7)
             .Distinct()
             .OrderBy(day => day)
             .ToArray();

                     return new
                     {
                         WklyOffMasID = profileId,
                         WklyOffCode = Convert.ToString(row["WklyOffCode"]) ?? "",
                         WklyOffTitle = Convert.ToString(row["WklyOffTitle"]) ?? "",
                         WklyOffEffectiveDate = row["WklyOffEffectiveDate"] == DBNull.Value
              ? DateTime.MinValue : Convert.ToDateTime(row["WklyOffEffectiveDate"]),
                         IsActive = row["IsActive"] != DBNull.Value && Convert.ToBoolean(row["IsActive"]),
                         IsDelete = row["IsDelete"] != DBNull.Value && Convert.ToBoolean(row["IsDelete"]),
                         EmployeeCount = employeeCounts.ContainsKey(profileId) ? employeeCounts[profileId] : 0,
                         SelectedDays = selectedDays
                     };
                 })
                 .Where(item => !item.IsDelete)
                 .OrderBy(item => item.WklyOffTitle)
                 .ToList();

                return Ok(new
                {
                    success = true,
                    items,
                    totalWeeklyOffs = items.Count,
                    activeWeeklyOffs = items.Count(item => item.IsActive),
                    inactiveWeeklyOffs = items.Count(item => !item.IsActive)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Weekly Off list retrieval failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Weekly Off information could not be retrieved."
                });
            }
        }
        [HttpPost, Route("weekly-offs/create/{adminEmployeeId:int}")]
        public IHttpActionResult CreateWeeklyOff(int adminEmployeeId, WeeklyOffCreateRequest input)
        {
            if (!Trusted())
                return UnauthorizedResult("The Weekly Off creation request is not authorised.");

            if (adminEmployeeId <= 0 || input == null ||
                string.IsNullOrWhiteSpace(input.WklyOffTitle) ||
                input.WklyOffEffectiveDate == DateTime.MinValue)
                return BadRequest("Weekly Off Title and Effective Date are required.");

            int[] requestedDays = input.SelectedDays ?? new int[0];
            if (requestedDays.Any(day => day < 1 || day > 7))
                return BadRequest("Weekly Off days must be between 1 and 7.");

            int[] selectedDays = requestedDays.Distinct().OrderBy(day => day).ToArray();
            if (selectedDays.Length == 0)
                return BadRequest("Select at least one weekly off day.");

            try
            {
                if (new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var dal = new clsWeeklyOffInfo();
                if (dal.GetWklyOffTitleByTitle(input.WklyOffTitle.Trim()) > 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "A Weekly Off profile with this title already exists."
                    });

                int id = dal.CreateWeeklyOffProfile(
                    input.WklyOffTitle.Trim(),
                    input.WklyOffEffectiveDate,
                    input.IsActive);

                if (id <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "The Weekly Off profile could not be created."
                    });

                // Persist every selected weekday in WklyOffProfileDetails.
                foreach (int day in selectedDays)
                {
                    int inserted = dal.InsertWeeklyOffDetailInfo(id, day, day);
                    if (inserted <= 0)
                    {
                        // Hide the incomplete profile rather than presenting a successful save.
                        dal.SoftDeleteWeeklyOffProfile(id);
                        throw new InvalidOperationException(
                            "Unable to save a selected Weekly Off day.");
                    }
                }

                return Ok(new
                {
                    success = true,
                    message = "Weekly Off profile and weekly off days created successfully.",
                    wklyOffMasID = id,
                    wklyOffCode = "WOF-" + id.ToString().PadLeft(4, '0'),
                    selectedDays
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Weekly Off create failed: {0}", ex);
                return Content(HttpStatusCode.Conflict, new
                {
                    success = false,
                    message = "Weekly Off profile creation failed. Please check the service log."
                });
            }
        }

        [HttpPost, Route("weekly-offs/update/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateWeeklyOff(int adminEmployeeId, WeeklyOffUpdateRequest input)
        {
            if (!Trusted())
                return UnauthorizedResult("The Weekly Off update request is not authorised.");

            if (adminEmployeeId <= 0 || input == null || input.WklyOffMasID <= 0 ||
               string.IsNullOrWhiteSpace(input.WklyOffTitle) ||
               input.WklyOffEffectiveDate == DateTime.MinValue)
                return BadRequest("Invalid Weekly Off information.");

            int[] selectedDays = (input.SelectedDays ?? new int[0])
                .Distinct()
                .ToArray();

            if (selectedDays.Any(day => day < 1 || day > 7))
                return BadRequest("Weekly Off days must be between 1 and 7.");

            if (selectedDays.Length == 0)
                return BadRequest("Select at least one weekly off day.");

            try
            {
                if (new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId) <= 0)
                    return NotFound();

                var dal = new clsWeeklyOffInfo();

                // Update the master record first.
                int masterRows = dal.UpdateWeeklyOffProfile(
                    input.WklyOffMasID,
                    input.WklyOffTitle.Trim(),
                    input.WklyOffEffectiveDate,
                    input.IsActive);

                if (masterRows <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "The Weekly Off profile was not updated."
                    });

                // Read existing child rows so their actual WklyOffDetID values can be deleted.
                var existingDetails = dal.getWeeklyOffDetailsInfo(input.WklyOffMasID)
                    ?? new System.Collections.Generic.List<WklyOffProfileDetailsInfo>();

                // Remove all existing child rows. The selected set is then reinserted,
                // ensuring unchecked days are removed and checked days are persisted.
                foreach (var detail in existingDetails)
                {
                    int deleted = dal.DeleteWeeklyOffDetailInfo(detail.WklyOffDetID);
                    if (deleted <= 0)
                        throw new InvalidOperationException(
                            "Unable to remove an existing Weekly Off detail row.");
                }

                // WklyOffDay uses 1=Monday through 7=Sunday.
                // WklyOffOrderID follows the same natural weekly order.
                foreach (int day in selectedDays.OrderBy(day => day))
                {
                    int inserted = dal.InsertWeeklyOffDetailInfo(
                        input.WklyOffMasID,
                        day,
                        day);

                    if (inserted <= 0)
                        throw new InvalidOperationException(
                            "Unable to save a selected Weekly Off day.");
                }

                return Ok(new
                {
                    success = true,
                    message = "Weekly Off profile and weekly off days updated successfully.",
                    selectedDays = selectedDays.OrderBy(day => day).ToArray()
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Weekly Off update failed: {0}", ex);
                return Content(HttpStatusCode.Conflict, new
                {
                    success = false,
                    message = "Weekly Off profile update failed. Please check the service log."
                });
            }
        }
        [HttpPost, Route("weekly-offs/status/{adminEmployeeId:int}")] public IHttpActionResult SetWeeklyOffStatus(int adminEmployeeId, WeeklyOffStatusRequest input) { if (!Trusted()) return UnauthorizedResult("The Weekly Off status request is not authorised."); if (adminEmployeeId <= 0 || input == null || input.WklyOffMasID <= 0) return BadRequest("A valid Weekly Off profile is required."); try { if (new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound(); int n = new clsWeeklyOffInfo().SetWeeklyOffProfileStatus(input.WklyOffMasID, input.IsActive); return n > 0 ? (IHttpActionResult)Ok(new { success = true, message = input.IsActive ? "Weekly Off profile enabled successfully." : "Weekly Off profile disabled successfully." }) : Content(HttpStatusCode.Conflict, new { success = false, message = "The Weekly Off status could not be updated." }); } catch (Exception ex) { System.Diagnostics.Trace.TraceError("Weekly Off status update failed: {0}", ex); return Content(HttpStatusCode.Conflict, new { success = false, message = "The Weekly Off status could not be updated." }); } }
        [HttpPost, Route("weekly-offs/delete/{adminEmployeeId:int}")] public IHttpActionResult DeleteWeeklyOff(int adminEmployeeId, WeeklyOffIdRequest input) { if (!Trusted()) return UnauthorizedResult("The Weekly Off delete request is not authorised."); if (adminEmployeeId <= 0 || input == null || input.WklyOffMasID <= 0) return BadRequest("A valid Weekly Off profile is required."); try { if (new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound(); int n = new clsWeeklyOffInfo().SoftDeleteWeeklyOffProfile(input.WklyOffMasID); return n > 0 ? (IHttpActionResult)Ok(new { success = true, message = "Weekly Off profile deleted successfully." }) : Content(HttpStatusCode.Conflict, new { success = false, message = "The Weekly Off profile could not be deleted." }); } catch (Exception ex) { System.Diagnostics.Trace.TraceError("Weekly Off delete failed: {0}", ex); return Content(HttpStatusCode.Conflict, new { success = false, message = "The Weekly Off profile could not be deleted." }); } }
        private IHttpActionResult UnauthorizedResult(string message) => Content(HttpStatusCode.Unauthorized, new { success = false, message });
        private bool Trusted() { string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"]; string supplied = Request.Headers.Contains("X-StaffSync-Profile-Key") ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null; if (string.IsNullOrWhiteSpace(expected) || expected == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || string.IsNullOrWhiteSpace(supplied)) return false; using (var sha = SHA256.Create()) { byte[] a = sha.ComputeHash(Encoding.UTF8.GetBytes(expected)), b = sha.ComputeHash(Encoding.UTF8.GetBytes(supplied)); int diff = a.Length ^ b.Length; for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i]; return diff == 0; } }
    }
}
