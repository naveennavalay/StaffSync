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
    /// Public holiday calendar endpoints for the active StaffSync client.
    /// Requests are accepted only from the trusted WebStaffSync server.
    /// Uses the existing clsPublicHolidayInfo DAL methods; no DAL changes are required.
    /// </summary>
    [RoutePrefix("api/public-holidays")]
    public sealed class PublicHolidaysController : ApiController
    {
        private const string ApiKeyHeader = "X-StaffSync-Profile-Key";

        /// <summary>
        /// Returns all public holidays for the supplied calendar year and active client.
        /// </summary>
        [HttpGet]
        [Route("{year:int}")]
        public IHttpActionResult GetYearlyHolidays(int year)
        {
            if (year < 2000 || year > 2100)
            {
                return BadRequest("A valid holiday year is required.");
            }

            if (!IsTrustedWebStaffSyncRequest())
            {
                return Content(HttpStatusCode.Unauthorized, new
                {
                    success = false,
                    message = "The request is not authorized."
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

                DateTime fromDate = new DateTime(year, 1, 1);
                DateTime toDate = new DateTime(year, 12, 31);

                var dal = new clsPublicHolidayInfo();
                List<PublicHolidayInfo> holidayList =
                    dal.getHolidayList(clientId, fromDate, toDate)
                    ?? new List<PublicHolidayInfo>();

                var rows = holidayList
                    .Where(x => x.PubHolDate.HasValue)
                    .OrderBy(x => x.PubHolDate.Value)
                    .Select(x => new
                    {
                        pubHolDetID = x.PubHolDetID,
                        pubHolMasID = x.PubHolMasID,
                        holidayTitle = x.PubHolidayTitle ?? string.Empty,
                        holidayDate = x.PubHolDate,
                        dayName = string.IsNullOrWhiteSpace(x.DayName)
                            ? x.PubHolDate.Value.ToString("dddd")
                            : x.DayName,
                        holidayType = x.PubHolTypeTitle ?? string.Empty,
                        pubHolTypeID = x.PubHolTypeID,
                        orderID = x.OrderID,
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
                    "Yearly public holiday retrieval failed for year {0}: {1}",
                    year, ex);

                return InternalServerError();
            }
        }

        /// <summary>
        /// Returns the holiday types used by the Public Holiday edit popup.
        /// </summary>
        [HttpGet]
        [Route("types")]
        public IHttpActionResult GetHolidayTypes()
        {
            if (!IsTrustedWebStaffSyncRequest())
            {
                return Content(HttpStatusCode.Unauthorized, new
                {
                    success = false,
                    message = "The request is not authorized."
                });
            }

            try
            {
                var dal = new clsPublicHolidayInfo();
                List<PublicHolidayType> holidayTypes =
                    dal.getHolidayTypeList() ?? new List<PublicHolidayType>();

                var rows = holidayTypes
                    .OrderBy(x => x.PubHolTypeTitle)
                    .Select(x => new
                    {
                        pubHolTypeID = x.PubHolTypeID,
                        pubHolTypeCode = x.PubHolTypeCode ?? string.Empty,
                        pubHolTypeTitle = x.PubHolTypeTitle ?? string.Empty
                    })
                    .ToList();

                return Ok(new
                {
                    success = true,
                    types = rows
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Public holiday type retrieval failed: {0}", ex);

                return InternalServerError();
            }
        }

        /// <summary>
        /// Updates the selected holiday by reusing the existing DAL update method.
        /// The holiday is first retrieved through getHolidayList for the active client,
        /// so the submitted detail ID must belong to that client.
        /// </summary>
        [HttpPut]
        [Route("update")]
        public IHttpActionResult UpdatePublicHoliday(PublicHolidayUpdateRequest model)
        {
            if (!IsTrustedWebStaffSyncRequest())
            {
                return Content(HttpStatusCode.Unauthorized, new
                {
                    success = false,
                    message = "The request is not authorized."
                });
            }

            if (model == null ||
                model.PubHolDetID <= 0 ||
                string.IsNullOrWhiteSpace(model.PubHolidayTitle) ||
                model.PubHolidayTitle.Trim().Length > 200 ||
                model.PubHolTypeID <= 0 ||
                model.PubHolDate == default(DateTime))
            {
                return Content(HttpStatusCode.BadRequest, new
                {
                    success = false,
                    message = "Enter a valid holiday name, date and holiday type."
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

                // Find the holiday within the active client's records.
                // This prevents updating a holiday belonging to another client.
                var dal = new clsPublicHolidayInfo();
                List<PublicHolidayInfo> clientHolidayList =
                    dal.getHolidayList(
                        clientId,
                        new DateTime(2000, 1, 1),
                        new DateTime(2100, 12, 31))
                    ?? new List<PublicHolidayInfo>();

                PublicHolidayInfo existing = clientHolidayList
                    .FirstOrDefault(x => x.PubHolDetID == model.PubHolDetID);

                if (existing == null)
                {
                    return Content(HttpStatusCode.NotFound, new
                    {
                        success = false,
                        message = "The selected holiday was not found for the active client."
                    });
                }

                // IMPORTANT:
                // Call the existing DAL method. Do not add or modify any DAL method.
                // OrderID is nullable in PublicHolidayInfo, so use its existing value
                // when present, otherwise pass zero.
                int existingOrderId = existing.OrderID.HasValue
                    ? existing.OrderID.Value
                    : 0;

                int updatedId = dal.UpdatePublicHolidayDetailInfo(
                    model.PubHolDetID,
                    existing.PubHolMasID,
                    model.PubHolidayTitle.Trim(),
                    model.PubHolDate.Date,
                    model.PubHolTypeID,
                    existingOrderId,
                    model.IsFestival);

                if (updatedId <= 0)
                {
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "The holiday could not be updated. Please refresh and try again."
                    });
                }

                return Ok(new
                {
                    success = true,
                    message = "Public holiday details updated successfully.",
                    pubHolDetID = updatedId
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Public holiday update failed for detail ID {0}: {1}",
                    model == null ? 0 : model.PubHolDetID,
                    ex);

                return InternalServerError();
            }
        }

        /// <summary>
        /// Validates the shared secret supplied by WebStaffSync.
        /// The browser must never call IntegrationService directly with this key.
        /// </summary>
        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = System.Configuration.ConfigurationManager
                .AppSettings["WebStaffSyncProfileApiKey"];

            if (string.IsNullOrWhiteSpace(expected))
            {
                System.Diagnostics.Trace.TraceError(
                    "WebStaffSyncProfileApiKey is not configured in IntegrationService.");
                return false;
            }

            IEnumerable<string> suppliedValues;
            if (!Request.Headers.TryGetValues(ApiKeyHeader, out suppliedValues))
            {
                return false;
            }

            string supplied = suppliedValues.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(supplied) ||
                supplied.Length != expected.Length)
            {
                return false;
            }

            // Constant-time comparison to avoid leaking secret-prefix information.
            int difference = 0;
            for (int i = 0; i < expected.Length; i++)
            {
                difference |= expected[i] ^ supplied[i];
            }

            return difference == 0;
        }
    }

    /// <summary>
    /// Request model for updating one public holiday detail.
    /// </summary>
    public sealed class PublicHolidayUpdateRequest
    {
        public int PubHolDetID { get; set; }
        public string PubHolidayTitle { get; set; }
        public DateTime PubHolDate { get; set; }
        public int PubHolTypeID { get; set; }
        public bool IsFestival { get; set; }
    }
}
