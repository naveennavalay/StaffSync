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
    [RoutePrefix("api/states-list-master-data-management")]
    public sealed class StatesListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetStates(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The States List request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();

                // GetStateList() already excludes deleted rows and calculates IsConfigured
                // from the Professional Tax master/detail slab tables.
                var states = new clsStates().GetStateList()
                    .OrderBy(x => x.StateTitle)
                    .ToList();

                return Ok(new
                {
                    success = true,
                    items = states,
                    totalStates = states.Count,
                    activeStates = states.Count(x => x.IsActive),
                    inactiveStates = states.Count(x => !x.IsActive),
                    configuredStates = states.Count(x => x.IsConfigured),
                    notConfiguredStates = states.Count(x => !x.IsConfigured)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("States list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "State information could not be retrieved." });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult CreateState(int adminEmployeeId, StateCreateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The state creation request is not authorised.");
            if (adminEmployeeId <= 0 || input == null) return BadRequest("A valid administrator and state details are required.");

            string title = (input.StateTitle ?? String.Empty).Trim();
            string initial = (input.StateInitial ?? String.Empty).Trim().ToUpperInvariant();
            if (String.IsNullOrWhiteSpace(title) || String.IsNullOrWhiteSpace(initial))
                return BadRequest("State Title and State Initial are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                var dal = new clsStates();
                var current = dal.GetStateList();
                if (current.Any(x => String.Equals((x.StateTitle ?? "").Trim(), title, StringComparison.OrdinalIgnoreCase)))
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A state with this title already exists." });

                // Existing desktop DB method generates STT-#### and returns the new StateID.
                int insertedId = dal.InsertState(String.Empty, title, initial, input.IsActive, false);
                if (insertedId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The state record could not be created." });

                // Read back the persisted code rather than reconstructing it; the legacy
                // database method owns StateCode generation.
                var insertedState = dal.GetStateList().FirstOrDefault(x => x.StateID == insertedId);
                return Ok(new
                {
                    success = true,
                    message = "State created successfully.",
                    stateId = insertedId,
                    stateCode = insertedState?.StateCode
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("State creation failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "The state could not be created. Please verify the details and try again." });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateState(int adminEmployeeId, StateUpdateRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The state update request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.StateID <= 0) return BadRequest("A valid state is required.");

            string title = (input.StateTitle ?? String.Empty).Trim();
            string initial = (input.StateInitial ?? String.Empty).Trim().ToUpperInvariant();
            if (String.IsNullOrWhiteSpace(title) || String.IsNullOrWhiteSpace(initial))
                return BadRequest("State Title and State Initial are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                var dal = new clsStates();
                var currentStates = dal.GetStateList();
                var current = currentStates.FirstOrDefault(x => x.StateID == input.StateID);
                if (current == null) return NotFound();
                if (currentStates.Any(x => x.StateID != input.StateID &&
                    String.Equals((x.StateTitle ?? "").Trim(), title, StringComparison.OrdinalIgnoreCase)))
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A state with this title already exists." });

                int affected = dal.UpdateState(input.StateID, current.StateCode, title, initial, input.IsActive, false);
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The state was not updated." });
                return Ok(new { success = true, message = "State updated successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("State update failed for {0}: {1}", input.StateID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The state could not be updated." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStateStatus(int adminEmployeeId, StateStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The state status request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.StateID <= 0) return BadRequest("A valid state is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                var current = new clsStates().GetStateList().FirstOrDefault(x => x.StateID == input.StateID);
                if (current == null) return NotFound();

                int affected = new clsStates().UpdateState(input.StateID, current.StateCode,
                    current.StateTitle, current.StateInitial, input.IsActive, false);
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The state status could not be updated." });
                return Ok(new { success = true, message = input.IsActive ? "State enabled successfully." : "State disabled successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("State status update failed for {0}: {1}", input.StateID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The state status could not be updated." });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult DeleteState(int adminEmployeeId, StateIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The state delete request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.StateID <= 0) return BadRequest("A valid state is required.");
            try
            {
                var employeeDal = new clsEmployeeMaster();
                if (employeeDal.GetEmployeeClientID(adminEmployeeId) <= 0) return NotFound();
                bool exists = new clsStates().GetStateList().Any(x => x.StateID == input.StateID);
                if (!exists) return NotFound();

                // The supplied desktop State Master calls DeleteState(), which hard-deletes the row.
                int affected = new clsStates().DeleteState(input.StateID);
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The state could not be deleted." });
                return Ok(new { success = true, message = "State deleted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("State deletion failed for {0}: {1}", input.StateID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The state could not be deleted." });
            }
        }

        public sealed class StateCreateRequest
        {
            public string StateTitle { get; set; }
            public string StateInitial { get; set; }
            public bool IsActive { get; set; }
        }
        public sealed class StateUpdateRequest
        {
            public int StateID { get; set; }
            public string StateTitle { get; set; }
            public string StateInitial { get; set; }
            public bool IsActive { get; set; }
        }
        public sealed class StateStatusRequest
        {
            public int StateID { get; set; }
            public bool IsActive { get; set; }
        }
        public sealed class StateIdRequest { public int StateID { get; set; } }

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
