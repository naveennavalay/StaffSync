using System;
using System.Linq;
using System.Net;
using System.Web.Http;
using DALStaffSync;
using ModelStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Read-only public holiday calendar for the active StaffSync client.
    /// Requests are accepted only from the trusted WebStaffSync server.
    /// </summary>
    [RoutePrefix("api/public-holidays")]
    public sealed class PublicHolidaysController : ApiController
    {
        private const string ApiKeyHeader = "X-StaffSync-Profile-Key";

        [HttpGet]
        [Route("{year:int}")]
        public IHttpActionResult GetYearlyHolidays(int year)
        {
            if (year < 2000 || year > 2100)
                return BadRequest("A valid holiday year is required.");

            if (!IsTrustedWebStaffSyncRequest())
                return Unauthorized();

            try
            {
                // The active client is established by the existing StaffSync
                // CurrentUser context. Never accept ClientID from the browser.
                int clientId = CurrentUser.ClientID;
                if (clientId <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "No active StaffSync client is selected."
                    });

                DateTime from = new DateTime(year, 1, 1);
                DateTime to = new DateTime(year, 12, 31);

                var dal = new clsPublicHolidayInfo();
                var holidays = dal.getHolidayList(clientId, from, to)
                    ?? new System.Collections.Generic.List<PublicHolidayInfo>();

                var rows = holidays
                    .Where(x => x.PubHolDate.HasValue)
                    .OrderBy(x => x.PubHolDate.Value)
                    .Select(x => new
                    {
                        holidayTitle = x.PubHolidayTitle ?? string.Empty,
                        holidayDate = x.PubHolDate,
                        dayName = x.DayName ?? x.PubHolDate.Value.ToString("dddd"),
                        holidayType = x.PubHolTypeTitle ?? string.Empty,
                        isFestival = x.IsFestival
                    })
                    .ToList();

                return Ok(new
                {
                    success = true,
                    clientId = clientId,
                    year = year,
                    count = rows.Count,
                    holidays = rows
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Yearly public holiday retrieval failed for year {0}: {1}", year, ex);
                return InternalServerError();
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            var expected = System.Configuration.ConfigurationManager
                .AppSettings["WebStaffSyncProfileApiKey"];

            if (string.IsNullOrWhiteSpace(expected))
                return false;

            System.Collections.Generic.IEnumerable<string> suppliedValues;
            if (!Request.Headers.TryGetValues(ApiKeyHeader, out suppliedValues))
                return false;

            var supplied = suppliedValues.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(supplied) || supplied.Length != expected.Length)
                return false;

            int difference = 0;
            for (int i = 0; i < expected.Length; i++)
                difference |= expected[i] ^ supplied[i];

            return difference == 0;
        }
    }
}
