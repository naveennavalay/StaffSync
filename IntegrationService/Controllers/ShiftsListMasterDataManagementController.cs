using DALStaffSync;
using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Configuration;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    public sealed class ShiftSaveRequest
    {
        public int ShiftID { get; set; }
        public string ShiftTitle { get; set; }
        public string ShiftInitial { get; set; }
        public string ShiftStart { get; set; }
        public string ShiftEnd { get; set; }
        public string GracePeriod { get; set; }
        public bool IsActive { get; set; }
    }
    public sealed class ShiftIdRequest { public int ShiftID { get; set; } }
    public sealed class ShiftStatusRequest { public int ShiftID { get; set; } public bool IsActive { get; set; } }

    [RoutePrefix("api/shifts-list-master-data-management")]
    public sealed class ShiftsListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetList(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Shifts request is not authorised." });
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                var shiftDal = new clsShiftMas();
                var items = shiftDal.GetShiftList() ?? new List<ShiftInfo>();
                items = items.Where(x => x != null && !x.IsDeleted).OrderBy(x => x.ShiftID).ToList();

                // Count each employee against their latest shift assignment only.
                // This follows getEmployeeSpecificShiftInfo(), which uses the latest EmpShiftInfoID per employee.
                var employeeCounts = shiftDal.GetShiftEmployeeCounts();
                var shiftItems = items.Select(x => new
                {
                    x.ShiftID,
                    x.ShiftCode,
                    x.ShiftTitle,
                    x.ShiftInitital,
                    x.ShiftStart,
                    x.ShiftEnd,
                    x.GracePeriod,
                    x.IsActive,
                    x.IsDeleted,
                    EmployeeCount = employeeCounts.ContainsKey(x.ShiftID) ? employeeCounts[x.ShiftID] : 0
                }).ToList();

                return Ok(new
                {
                    success = true,
                    items = shiftItems,
                    totalShifts = items.Count,
                    activeShifts = items.Count(x => x.IsActive),
                    inactiveShifts = items.Count(x => !x.IsActive)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Shifts List retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Shift information could not be retrieved." });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult Create(int adminEmployeeId, ShiftSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Shift creation request is not authorised." });
            if (adminEmployeeId <= 0 || input == null) return BadRequest("Valid administrator and shift details are required.");
            if (!TryValidate(input, out DateTime start, out DateTime end, out DateTime grace, out string message)) return BadRequest(message);
            try
            {
                var dal = new clsShiftMas();
                if (dal.GetShiftList().Any(x => !x.IsDeleted && string.Equals((x.ShiftTitle ?? "").Trim(), input.ShiftTitle.Trim(), StringComparison.OrdinalIgnoreCase)))
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A shift with this title already exists." });
                // DAL generates the primary key and ShiftCode. The desktop implementation's DB layer
                // generates STT-; this web method normalizes the saved code to the established SHT- format.
                int id = dal.InsertShiftMasInfo("", input.ShiftTitle.Trim(), input.ShiftInitial.Trim(), start, end, grace, input.IsActive, false);
                if (id <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "The shift could not be created." });
                dal.UpdateShiftMasInfo(id, "SHT-" + id.ToString("D4"), input.ShiftTitle.Trim(), input.ShiftInitial.Trim(), start, end, grace, input.IsActive, false);
                var saved = dal.GetShiftList().FirstOrDefault(x => x.ShiftID == id);
                if (saved == null) return Content(HttpStatusCode.Conflict, new { success = false, message = "Shift was created but read-back failed." });
                return Ok(new { success = true, message = "Shift created successfully.", item = saved });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Shift creation failed: {0}", ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The shift could not be created." });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult Update(int adminEmployeeId, ShiftSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Shift update request is not authorised." });
            if (adminEmployeeId <= 0 || input == null || input.ShiftID <= 0) return BadRequest("A valid shift is required.");
            if (!TryValidate(input, out DateTime start, out DateTime end, out DateTime grace, out string message)) return BadRequest(message);
            try
            {
                var dal = new clsShiftMas();
                var current = dal.GetShiftList().FirstOrDefault(x => x.ShiftID == input.ShiftID && !x.IsDeleted);
                if (current == null) return NotFound();
                if (dal.GetShiftList().Any(x => x.ShiftID != input.ShiftID && !x.IsDeleted && string.Equals((x.ShiftTitle ?? "").Trim(), input.ShiftTitle.Trim(), StringComparison.OrdinalIgnoreCase)))
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A shift with this title already exists." });
                int affected = dal.UpdateShiftMasInfo(input.ShiftID, current.ShiftCode, input.ShiftTitle.Trim(), input.ShiftInitial.Trim(), start, end, grace, input.IsActive, false);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "The shift was not updated." });
                var saved = dal.GetShiftList().FirstOrDefault(x => x.ShiftID == input.ShiftID);
                if (saved == null) return Content(HttpStatusCode.Conflict, new { success = false, message = "Shift update was submitted but read-back failed." });
                return Ok(new { success = true, message = "Shift updated successfully.", item = saved });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Shift update failed for {0}: {1}", input.ShiftID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The shift could not be updated." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStatus(int adminEmployeeId, ShiftStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Shift status request is not authorised." });
            if (adminEmployeeId <= 0 || input == null || input.ShiftID <= 0) return BadRequest("A valid shift is required.");
            try
            {
                var dal = new clsShiftMas();
                var current = dal.GetShiftList().FirstOrDefault(x => x.ShiftID == input.ShiftID && !x.IsDeleted);
                if (current == null) return NotFound();
                int affected = dal.UpdateShiftMasInfo(current.ShiftID, current.ShiftCode, current.ShiftTitle, current.ShiftInitital,
                    current.ShiftStart ?? DateTime.Today, current.ShiftEnd ?? DateTime.Today, current.GracePeriod ?? DateTime.Today, input.IsActive, false);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Shift status could not be updated." });
                return Ok(new { success = true, message = input.IsActive ? "Shift enabled successfully." : "Shift disabled successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Shift status update failed for {0}: {1}", input.ShiftID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Shift status could not be updated." });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult Delete(int adminEmployeeId, ShiftIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Shift delete request is not authorised." });
            if (adminEmployeeId <= 0 || input == null || input.ShiftID <= 0) return BadRequest("A valid shift is required.");
            try
            {
                var dal = new clsShiftMas();
                var current = dal.GetShiftList().FirstOrDefault(x => x.ShiftID == input.ShiftID && !x.IsDeleted);
                if (current == null) return NotFound();
                if (dal.IsShiftAssigned(input.ShiftID))
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "This shift is assigned to one or more employees and cannot be deleted. Disable it instead." });
                int affected = dal.DeleteShiftMasInfo(input.ShiftID);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "The shift could not be deleted." });
                return Ok(new { success = true, message = "Shift deleted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Shift deletion failed for {0}: {1}", input.ShiftID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The shift could not be deleted." });
            }
        }

        private static bool TryValidate(ShiftSaveRequest input, out DateTime start, out DateTime end, out DateTime grace, out string message)
        {
            start = end = grace = DateTime.Today;
            message = null;
            if (String.IsNullOrWhiteSpace(input.ShiftTitle)) { message = "Shift Title is required."; return false; }
            if (String.IsNullOrWhiteSpace(input.ShiftInitial)) { message = "Shift Initial is required."; return false; }
            if (!DateTime.TryParseExact(input.ShiftStart ?? "", "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out start)) { message = "Enter a valid Shift Start Time in HH:mm format."; return false; }
            if (!DateTime.TryParseExact(input.ShiftEnd ?? "", "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out end)) { message = "Enter a valid Shift End Time in HH:mm format."; return false; }
            var parts = (input.GracePeriod ?? "").Split(':');
            int minutes, seconds;
            if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out minutes) ||
                !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out seconds) || minutes < 0 || seconds < 0 || seconds > 59 || minutes * 60 + seconds > 3600)
            { message = "Grace Period must be between 00:00 and 60:00 (mm:ss)."; return false; }
            grace = DateTime.Today.AddMinutes(minutes).AddSeconds(seconds);
            return true;
        }

        private static bool FixedTimeEquals(string left, string right)
        {
            if (left == null || right == null) return false;
            int diff = left.Length ^ right.Length;
            int max = Math.Max(left.Length, right.Length);
            for (int i = 0; i < max; i++)
            {
                char a = i < left.Length ? left[i] : '\0';
                char b = i < right.Length ? right[i] : '\0';
                diff |= a ^ b;
            }
            return diff == 0;
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string supplied = Request.Headers.Contains("X-StaffSync-Profile-Key") ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            return !String.IsNullOrWhiteSpace(expected) && !String.IsNullOrWhiteSpace(supplied) &&
                FixedTimeEquals(expected, supplied);
        }
    }
}
