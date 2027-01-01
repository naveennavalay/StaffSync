using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Web.Http;
using DALStaffSync;
using ModelStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Public holiday endpoints used by the trusted WebStaffSync MVC proxy.
    /// Does not modify DALStaffSync.clsPublicHolidayInfo.cs.
    /// </summary>
    [RoutePrefix("api/public-holidays")]
    public sealed class PublicHolidaysController : ApiController
    {
        private const string ApiKeyHeader = "X-StaffSync-Profile-Key";
        private static readonly object CurrentYearSeedLock = new object();

        /// <summary>
        /// GET api/public-holidays/types
        /// </summary>
        [HttpGet]
        [Route("types")]
        public IHttpActionResult GetHolidayTypes()
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new
                {
                    success = false,
                    message = "The public holiday type request is not authorised."
                });

            try
            {
                var types = new clsPublicHolidayInfo().getHolidayTypeList()
                    ?? new List<PublicHolidayType>();

                var rows = types.Select(x => new
                {
                    pubHolTypeID = x.PubHolTypeID,
                    pubHolTypeCode = x.PubHolTypeCode ?? String.Empty,
                    pubHolTypeTitle = x.PubHolTypeTitle ?? String.Empty
                }).ToList();

                return Ok(new
                {
                    success = true,
                    count = rows.Count,
                    types = rows
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Public holiday type retrieval failed: {0}", ex);

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Public holiday types could not be retrieved."
                });
            }
        }

        /// <summary>
        /// GET api/public-holidays/2027
        /// </summary>
        [HttpGet]
        [Route("{year:int}")]
        public IHttpActionResult GetYearlyHolidays(int year)
        {
            if (year < 2000 || year > 2100)
                return BadRequest("A valid holiday year is required.");

            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new
                {
                    success = false,
                    message = "The public holiday request is not authorised."
                });

            try
            {
                int clientId = CurrentUser.ClientID;
                if (clientId <= 0)
                {
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "No active StaffSync client is selected."
                    });
                }

                var dal = new clsPublicHolidayInfo();
                var from = new DateTime(year, 1, 1);
                var to = new DateTime(year, 12, 31);

                var holidays = dal.getHolidayList(clientId, from, to)
                    ?? new List<PublicHolidayInfo>();

                int copiedCount = 0;
                bool copiedFromPreviousYear = false;

                // Populate only the actual current calendar year, and only
                // when it has no existing holiday details. Historical and
                // future year selections are never auto-populated.
                if (year == DateTime.Today.Year && holidays.Count == 0)
                {
                    lock (CurrentYearSeedLock)
                    {
                        // Re-read inside the lock so a concurrent request
                        // does not start a second copy after the first one.
                        holidays = dal.getHolidayList(clientId, from, to)
                            ?? new List<PublicHolidayInfo>();

                        if (holidays.Count == 0)
                        {
                            var previousYearHolidays = dal.getHolidayList(
                                    clientId,
                                    new DateTime(year - 1, 1, 1),
                                    new DateTime(year - 1, 12, 31))
                                ?? new List<PublicHolidayInfo>();

                            previousYearHolidays = previousYearHolidays
                                .Where(x => x != null
                                    && x.PubHolMasID > 0
                                    && x.PubHolTypeID > 0
                                    && !String.IsNullOrWhiteSpace(x.PubHolidayTitle))
                                .OrderBy(x => x.PubHolDate)
                                .ToList();

                            foreach (var source in previousYearHolidays)
                            {
                                // Keep the existing master association. The
                                // existing DAL insert method accepts the
                                // master ID and creates only a detail record.
                                // User-approved copied date: 01-Jan-current year.
                                int insertedId = dal.InsertPublicHolidayDetailInfo(
                                    source.PubHolMasID,
                                    source.PubHolidayTitle.Trim(),
                                    new DateTime(year, 1, 1),
                                    source.PubHolTypeID,
                                    source.OrderID ?? 0,
                                    source.IsFestival);

                                if (insertedId <= 0)
                                {
                                    throw new InvalidOperationException(
                                        "A copied public holiday record could not be inserted.");
                                }

                                copiedCount++;
                            }

                            copiedFromPreviousYear = copiedCount > 0;
                        }

                        holidays = dal.getHolidayList(clientId, from, to)
                            ?? new List<PublicHolidayInfo>();
                    }
                }

                var rows = holidays
                    .Where(x => x != null && x.PubHolDate.HasValue)
                    .OrderBy(x => x.PubHolDate.Value)
                    .Select(x => new
                    {
                        pubHolDetID = x.PubHolDetID,
                        pubHolMasID = x.PubHolMasID,
                        holidayTitle = x.PubHolidayTitle ?? String.Empty,
                        holidayDate = x.PubHolDate,
                        pubHolTypeID = x.PubHolTypeID,
                        holidayType = x.PubHolTypeTitle ?? String.Empty,
                        dayName = x.DayName ?? x.PubHolDate.Value.ToString("dddd"),
                        isFestival = x.IsFestival
                    })
                    .ToList();

                return Ok(new
                {
                    success = true,
                    clientId = clientId,
                    year = year,
                    count = rows.Count,
                    copiedFromPreviousYear = copiedFromPreviousYear,
                    copiedCount = copiedCount,
                    holidays = rows
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Yearly public holiday retrieval/initialisation failed for year {0}: {1}",
                    year, ex);

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Public holiday information could not be loaded or initialized."
                });
            }
        }

        /// <summary>
        /// POST api/public-holidays/update
        /// </summary>
        [HttpPost]
        [Route("update")]
        public IHttpActionResult UpdatePublicHoliday(PublicHolidayUpdateRequest model)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new
                {
                    success = false,
                    message = "The public holiday update request is not authorised."
                });

            if (model == null
                || model.PubHolDetID <= 0
                || String.IsNullOrWhiteSpace(model.PubHolidayTitle)
                || model.PubHolTypeID <= 0
                || model.PubHolDate == default(DateTime))
            {
                return Content(HttpStatusCode.BadRequest, new
                {
                    success = false,
                    message = "Holiday Name, Date and Holiday Type are required."
                });
            }

            try
            {
                int clientId = CurrentUser.ClientID;
                if (clientId <= 0)
                {
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "No active StaffSync client is selected."
                    });
                }

                var dal = new clsPublicHolidayInfo();
                var allHolidays = dal.getHolidayList(
                        clientId,
                        new DateTime(2000, 1, 1),
                        new DateTime(2100, 12, 31))
                    ?? new List<PublicHolidayInfo>();

                var existing = allHolidays.FirstOrDefault(x =>
                    x.PubHolDetID == model.PubHolDetID
                    && (model.PubHolMasID <= 0 || x.PubHolMasID == model.PubHolMasID));

                if (existing == null)
                {
                    return Content(HttpStatusCode.NotFound, new
                    {
                        success = false,
                        message = "The selected public holiday was not found for the active client."
                    });
                }

                int updatedId = dal.UpdatePublicHolidayDetailInfo(
                    model.PubHolDetID,
                    existing.PubHolMasID,
                    model.PubHolidayTitle.Trim(),
                    model.PubHolDate.Date,
                    model.PubHolTypeID,
                    existing.OrderID ?? 0,
                    model.IsFestival);

                if (updatedId <= 0)
                {
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "The public holiday could not be updated. Please refresh and try again."
                    });
                }

                return Ok(new
                {
                    success = true,
                    pubHolDetID = updatedId,
                    message = "Public holiday details updated successfully."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Public holiday update failed for detail ID {0}: {1}",
                    model.PubHolDetID, ex);

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Public holiday details could not be updated."
                });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            var expected = System.Configuration.ConfigurationManager
                .AppSettings["WebStaffSyncProfileApiKey"];

            if (String.IsNullOrWhiteSpace(expected))
                return false;

            IEnumerable<string> suppliedValues;
            if (!Request.Headers.TryGetValues(ApiKeyHeader, out suppliedValues))
                return false;

            var supplied = suppliedValues.FirstOrDefault();
            if (String.IsNullOrWhiteSpace(supplied) || supplied.Length != expected.Length)
                return false;

            int difference = 0;
            for (int i = 0; i < expected.Length; i++)
                difference |= expected[i] ^ supplied[i];

            return difference == 0;
        }
    }

    /// <summary>
    /// Update payload received from the existing PublicHolidayConfiguration view.
    /// </summary>
    public sealed class PublicHolidayUpdateRequest
    {
        public int PubHolDetID { get; set; }
        public int PubHolMasID { get; set; }
        public string PubHolidayTitle { get; set; }
        public DateTime PubHolDate { get; set; }
        public int PubHolTypeID { get; set; }
        public bool IsFestival { get; set; }
    }
}
