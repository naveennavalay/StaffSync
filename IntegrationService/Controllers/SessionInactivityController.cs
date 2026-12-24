using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Configuration;
using System.Web.Http;
using DALStaffSync;
using ModelStaffSync;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/session-inactivity")]
    public sealed class SessionInactivityController : ApiController
    {
        [HttpGet]
        [Route("settings")]
        public IHttpActionResult GetSettings()
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Content(System.Net.HttpStatusCode.Unauthorized,
                    new { success = false, message = "The session settings request is not authorised." });

            try
            {
                var settingsDal = new clsAppSettings();

                AppSettings warningSetting =
                    settingsDal.GetSpecificAppSettingsInfo("Inactivity Warning");
                AppSettings logoutSetting =
                    settingsDal.GetSpecificAppSettingsInfo("Automatic Logout");

                if (warningSetting == null ||
                    !int.TryParse(warningSetting.AppSettingValue, out int warningMinutes) ||
                    warningMinutes < 1)
                {
                    return Content(System.Net.HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "AppSettings value for 'Inactivity Warning' must be a positive number of minutes."
                    });
                }

                if (logoutSetting == null ||
                    !int.TryParse(logoutSetting.AppSettingValue, out int logoutMinutes) ||
                    logoutMinutes <= warningMinutes)
                {
                    return Content(System.Net.HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "AppSettings value for 'Automatic Logout' must be a number greater than 'Inactivity Warning'."
                    });
                }

                return Ok(new
                {
                    success = true,
                    warningMinutes = warningMinutes,
                    logoutMinutes = logoutMinutes
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Session inactivity settings could not be loaded: {0}", ex);

                return Content(System.Net.HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Session inactivity settings could not be loaded from AppSettings."
                });
            }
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
                byte[] expected = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey));
                byte[] actual = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey));
                int difference = expected.Length ^ actual.Length;
                for (int i = 0; i < expected.Length; i++)
                    difference |= expected[i] ^ actual[i];
                return difference == 0;
            }
        }
    }
}