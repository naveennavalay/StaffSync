using DALStaffSync;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/weekly-off-configuration-master-data-management")]
    public sealed class WeeklyOffConfigurationMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetList(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Weekly Off Configuration request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                var dal = new clsWeeklyOffInfo();
                var table = dal.GetAllWeeklyOffProfiles();
                var items = new List<WeeklyOffConfigurationItem>();
                foreach (DataRow row in table.Rows)
                {
                    int id = Convert.ToInt32(row["WklyOffMasID"]);
                    var days = dal.getWeeklyOffDetailsInfo(id) ?? new List<ModelStaffSync.WklyOffProfileDetailsInfo>();
                    items.Add(new WeeklyOffConfigurationItem
                    {
                        WklyOffMasID = id,
                        WklyOffCode = Convert.ToString(row["WklyOffCode"]) ?? "",
                        WklyOffTitle = Convert.ToString(row["WklyOffTitle"]) ?? "",
                        WklyOffEffectiveDate = row["WklyOffEffectiveDate"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["WklyOffEffectiveDate"]),
                        IsActive = row["IsActive"] != DBNull.Value && Convert.ToBoolean(row["IsActive"]),
                        WklyOffDays = days.OrderBy(x => x.WklyOffDay).Select(x => DayName(x.WklyOffDay)).ToList(),
                        Days = days.OrderBy(x => x.WklyOffDay).Select(x => new WeeklyOffDayItem {
                            WklyOffDetID = x.WklyOffDetID, WklyOffDay = x.WklyOffDay, WklyOffOrderID = x.WklyOffOrderID
                        }).ToList()
                    });
                }
                items = items.OrderBy(x => x.WklyOffTitle).ToList();
                return Ok(new { success = true, items, totalProfiles = items.Count,
                    activeProfiles = items.Count(x => x.IsActive), inactiveProfiles = items.Count(x => !x.IsActive) });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Weekly Off list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Weekly Off profiles could not be retrieved." });
            }
        }

        [HttpPost, Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult Save(int adminEmployeeId, WeeklyOffConfigurationSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Weekly Off save request is not authorised.");
            if (adminEmployeeId <= 0 || input == null) return BadRequest("Valid administrator and profile details are required.");
            string title = (input.WklyOffTitle ?? "").Trim();
            if (String.IsNullOrWhiteSpace(title)) return BadRequest("Weekly Off Title is required.");
            if (input.WklyOffEffectiveDate == default(DateTime)) return BadRequest("Effective From date is required.");
            var selected = (input.SelectedDays ?? new List<int>()).Distinct().OrderBy(x => x).ToList();
            if (selected.Count == 0 || selected.Any(x => x < 1 || x > 7))
                return BadRequest("Select at least one valid weekly off day.");

            try
            {
                var dal = new clsWeeklyOffInfo();
                var table = dal.GetAllWeeklyOffProfiles();
                int duplicate = table.AsEnumerable()
                    .Where(r => String.Equals(Convert.ToString(r["WklyOffTitle"])?.Trim(), title, StringComparison.OrdinalIgnoreCase))
                    .Select(r => Convert.ToInt32(r["WklyOffMasID"])).FirstOrDefault();
                if (duplicate > 0 && duplicate != input.WklyOffMasID)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A Weekly Off profile with this title already exists." });

                int id;
                if (input.WklyOffMasID <= 0)
                {
                    id = dal.CreateWeeklyOffProfile(title, input.WklyOffEffectiveDate.Date, true);
                    if (id <= 0) return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Weekly Off profile could not be created." });
                }
                else
                {
                    int changed = dal.UpdateWeeklyOffProfile(input.WklyOffMasID, title, input.WklyOffEffectiveDate.Date, input.IsActive);
                    if (changed <= 0) return Content(HttpStatusCode.NotFound, new { success = false, message = "Weekly Off profile was not found or could not be updated." });
                    id = input.WklyOffMasID;
                }

                // Keep existing detail rows; add newly checked days and remove unchecked days.
                var current = dal.getWeeklyOffDetailsInfo(id) ?? new List<ModelStaffSync.WklyOffProfileDetailsInfo>();
                foreach (var day in current.Where(x => !selected.Contains(x.WklyOffDay)))
                    dal.DeleteWeeklyOffDetailInfo(day.WklyOffDetID);
                foreach (int day in selected.Where(x => !current.Any(d => d.WklyOffDay == x)))
                    dal.InsertWeeklyOffDetailInfo(id, day, day);

                return Ok(new { success = true, message = input.WklyOffMasID <= 0
                    ? "Weekly Off profile created successfully." : "Weekly Off profile updated successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Weekly Off save failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Weekly Off profile could not be saved." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStatus(int adminEmployeeId, WeeklyOffConfigurationStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Weekly Off status request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.WklyOffMasID <= 0) return BadRequest("A valid Weekly Off profile is required.");
            try
            {
                int changed = new clsWeeklyOffInfo().SetWeeklyOffProfileStatus(input.WklyOffMasID, input.IsActive);
                if (changed > 0) return Ok(new { success = true, message = input.IsActive ? "Weekly Off profile enabled successfully." : "Weekly Off profile disabled successfully." });
                return Content(HttpStatusCode.NotFound, new { success = false, message = "Weekly Off profile was not found." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Weekly Off status update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Weekly Off profile status could not be updated." });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult Delete(int adminEmployeeId, WeeklyOffConfigurationStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Weekly Off delete request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.WklyOffMasID <= 0) return BadRequest("A valid Weekly Off profile is required.");
            try
            {
                int changed = new clsWeeklyOffInfo().SoftDeleteWeeklyOffProfile(input.WklyOffMasID);
                if (changed > 0) return Ok(new { success = true, message = "Weekly Off profile deleted successfully." });
                return Content(HttpStatusCode.NotFound, new { success = false, message = "Weekly Off profile was not found." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Weekly Off delete failed: {0}", ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Weekly Off profile could not be deleted." });
            }
        }

        private static string DayName(int day)
        {
            switch (day) { case 1: return "Monday"; case 2: return "Tuesday"; case 3: return "Wednesday";
                case 4: return "Thursday"; case 5: return "Friday"; case 6: return "Saturday"; case 7: return "Sunday"; default: return ""; }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            IEnumerable<string> values;
            if (String.IsNullOrWhiteSpace(expected) || !Request.Headers.TryGetValues("X-StaffSync-Profile-Key", out values)) return false;
            string supplied = values.FirstOrDefault();
            if (String.IsNullOrWhiteSpace(supplied)) return false;
            byte[] a = Encoding.UTF8.GetBytes(expected), b = Encoding.UTF8.GetBytes(supplied);
            if (a.Length != b.Length) return false;
            int difference = 0;
            for (int i = 0; i < a.Length; i++) difference |= a[i] ^ b[i];
            return difference == 0;
        }

        private IHttpActionResult UnauthorizedResult(string message)
            => Content(HttpStatusCode.Unauthorized, new { success = false, message });
    }

    public sealed class WeeklyOffConfigurationItem
    {
        public int WklyOffMasID { get; set; }
        public string WklyOffCode { get; set; }
        public string WklyOffTitle { get; set; }
        public DateTime? WklyOffEffectiveDate { get; set; }
        public bool IsActive { get; set; }
        public List<string> WklyOffDays { get; set; } = new List<string>();
        public List<WeeklyOffDayItem> Days { get; set; } = new List<WeeklyOffDayItem>();
    }
    public sealed class WeeklyOffDayItem
    {
        public int WklyOffDetID { get; set; }
        public int WklyOffDay { get; set; }
        public int WklyOffOrderID { get; set; }
    }
    public sealed class WeeklyOffConfigurationSaveRequest
    {
        public int WklyOffMasID { get; set; }
        public string WklyOffTitle { get; set; }
        public DateTime WklyOffEffectiveDate { get; set; }
        public bool IsActive { get; set; } = true;
        public List<int> SelectedDays { get; set; } = new List<int>();
    }
    public sealed class WeeklyOffConfigurationStatusRequest
    {
        public int WklyOffMasID { get; set; }
        public bool IsActive { get; set; }
    }
}
