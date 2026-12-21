using System;
using System.Globalization;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using WebStaffSync.Infrastructure;
using WebStaffSync.Models;

namespace WebStaffSync.Controllers
{
    [Authorize]
    public sealed class MyLeavesController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<MyLeavesController> _logger;

        public MyLeavesController(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<MyLeavesController> logger)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? client)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, "Tenant configuration is missing.");

            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(Index), new { client = clientSlug });

            ViewBag.ClientSlug = clientSlug;
            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var employeeId) || employeeId <= 0)
                return Forbid();

            var model = new MyLeavesViewModel();
            ViewBag.HolidayYear = DateTime.Today.Year;
            ViewBag.YearlyHolidays = new System.Collections.Generic.List<PublicHolidayRowViewModel>();

            try
            {
                using var response = await SendLeavesRequest(employeeId);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("My Leaves API returned {StatusCode} for employee {EmployeeId}.",
                        (int)response.StatusCode, employeeId);
                    model.ErrorMessage = "Leave information is temporarily unavailable.";
                    return View(model);
                }

                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var root = document.RootElement;

                model.AvailableLeave = ReadDecimal(root, "availableLeave");
                if (root.TryGetProperty("summary", out var summary))
                {
                    model.TotalAllotted = ReadDecimal(summary, "totalAllotted");
                    model.TotalUsed = ReadDecimal(summary, "totalUsed");
                    model.TotalBalance = ReadDecimal(summary, "totalBalance");
                }

                if (root.TryGetProperty("entitlements", out var entitlements) &&
                    entitlements.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in entitlements.EnumerateArray())
                    {
                        model.Entitlements.Add(new LeaveEntitlementRow
                        {
                            LeaveTypeID = ReadInt(item, "leaveTypeId"),
                            LeaveType = ReadString(item, "leaveType"),
                            IsPaid = ReadBool(item, "isPaid"),
                            TotalLeaves = ReadDecimal(item, "totalLeaves"),
                            UsedLeaves = ReadDecimal(item, "usedLeaves"),
                            BalanceLeaves = ReadDecimal(item, "balanceLeaves")
                        });
                    }
                }

                if (root.TryGetProperty("history", out var history) &&
                    history.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in history.EnumerateArray())
                    {
                        model.History.Add(new LeaveHistoryRow
                        {
                            LeaveTransactionId = ReadInt(item, "leaveTransactionId"),
                            LeaveType = ReadString(item, "leaveType"),
                            LeaveFrom = ReadDate(item, "leaveFrom"),
                            LeaveTo = ReadDate(item, "leaveTo"),
                            LeaveMode = ReadString(item, "leaveMode"),
                            LeaveDuration = ReadDecimal(item, "leaveDuration"),
                            Comments = ReadString(item, "comments"),
                            Status = ReadString(item, "status"),
                            Canceled = ReadBool(item, "canceled")
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to load My Leaves for employee {EmployeeId}.", employeeId);
                model.ErrorMessage = "Unable to load leave information at this time.";
            }

            // Holidays are loaded separately. A holiday-service failure must not
            // prevent the employee from viewing their leave balances and history.
            try
            {
                ViewBag.YearlyHolidays = await LoadPublicHolidaysAsync(DateTime.Today.Year);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unable to load public holidays for year {Year}.", DateTime.Today.Year);
                ViewBag.HolidayError = "Yearly holiday information is temporarily unavailable.";
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestLeave(string? client, [FromBody] LeaveRequestInput input)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect) || redirect)
                return BadRequest(new { success = false, message = "Invalid client context. Please reload the page." });

            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var employeeId) || employeeId <= 0)
                return Forbid();

            if (input == null || input.LeaveTypeId <= 0 || input.LeaveFrom == DateTime.MinValue ||
                input.LeaveTo == DateTime.MinValue || input.LeaveTo.Date < input.LeaveFrom.Date ||
                string.IsNullOrWhiteSpace(input.LeaveMode))
                return BadRequest(new { success = false, message = "Please provide valid leave details." });

            try
            {
                var apiKey = _configuration["IntegrationService:ProfileApiKey"];
                if (string.IsNullOrWhiteSpace(apiKey))
                    throw new InvalidOperationException("IntegrationService:ProfileApiKey is not configured.");

                var http = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Post, $"api/employee-leaves/{employeeId}/request");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(JsonSerializer.Serialize(new
                {
                    leaveTypeId = input.LeaveTypeId,
                    leaveFrom = input.LeaveFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    leaveTo = input.LeaveTo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    leaveMode = input.LeaveMode,
                    leaveNote = input.LeaveNote ?? string.Empty,
                    allowBackDated = input.AllowBackDated
                }), System.Text.Encoding.UTF8, "application/json");

                using var response = await http.SendAsync(request);
                var responseText = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    var errorMessage = "The leave request could not be submitted. IntegrationService returned HTTP " +
                        (int)response.StatusCode + ".";
                    try
                    {
                        using var errorDocument = JsonDocument.Parse(responseText);
                        var errorRoot = errorDocument.RootElement;
                        if (errorRoot.TryGetProperty("message", out var message))
                            errorMessage = message.ToString();
                        else if (errorRoot.TryGetProperty("Message", out var legacyMessage))
                            errorMessage = legacyMessage.ToString();
                    }
                    catch (JsonException)
                    {
                        _logger.LogWarning(
                            "IntegrationService returned a non-JSON leave error. HTTP {StatusCode}. Response: {Response}",
                            (int)response.StatusCode, responseText);
                    }
                    return StatusCode((int)response.StatusCode, new { success = false, message = errorMessage });
                }

                // IntegrationService may successfully save the leave request but return
                // an empty/non-JSON response body. A response-body parsing failure here
                // must not turn an already-saved request into an HTTP 500 in the UI.
                var successMessageText = "Leave request submitted successfully.";

                if (!string.IsNullOrWhiteSpace(responseText))
                {
                    try
                    {
                        using var document = JsonDocument.Parse(responseText);
                        var root = document.RootElement;

                        if (root.ValueKind == JsonValueKind.Object)
                        {
                            if (root.TryGetProperty("message", out var successMessage) ||
                                root.TryGetProperty("Message", out successMessage))
                            {
                                var returnedMessage = successMessage.ToString();
                                if (!string.IsNullOrWhiteSpace(returnedMessage))
                                    successMessageText = returnedMessage;
                            }
                        }
                    }
                    catch (JsonException)
                    {
                        // The HTTP status is successful, so treat the save as successful.
                        // Do not expose a parsing error after the database operation completed.
                        _logger.LogWarning(
                            "IntegrationService successfully processed leave request for employee {EmployeeId}, but returned a non-JSON success response.",
                            employeeId);
                    }
                }

                return Ok(new
                {
                    success = true,
                    message = successMessageText
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Leave request submission failed for employee {EmployeeId}.", employeeId);
                return StatusCode(500, new { success = false, message = "Unable to submit the leave request at this time." });
            }
        }

        [HttpGet]
        [Authorize(Roles = "Global Administrator")]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Count(string? client)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect) || redirect)
                return BadRequest(new { success = false, message = "Invalid client context. Please reload the page." });

            var employeeIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(employeeIdText, out var approverId) || approverId <= 0)
                return Forbid();

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "Leave approval service is not configured." });

            try
            {
                // Reuse the existing IntegrationService leave-approval queue.
                // No new DAL query or duplicate approval workflow is introduced.
                var http = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"api/leave-approvals/pending?approverId={approverId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);

                using var response = await http.SendAsync(request);
                var responseText = await response.Content.ReadAsStringAsync();

                Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
                Response.Headers["Pragma"] = "no-cache";
                Response.Headers["Expires"] = "0";

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "Pending leave approval count lookup returned HTTP {StatusCode} for approver {ApproverId}.",
                        (int)response.StatusCode, approverId);
                    return StatusCode((int)response.StatusCode,
                        new { success = false, message = "Unable to retrieve pending leave approvals." });
                }

                using var document = JsonDocument.Parse(responseText);
                var root = document.RootElement;
                var count = 0;

                if (root.ValueKind == JsonValueKind.Object &&
                    root.TryGetProperty("items", out var items) &&
                    items.ValueKind == JsonValueKind.Array)
                {
                    count = items.GetArrayLength();
                }

                return Ok(new { success = true, count });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Pending leave approval count lookup failed for approver {ApproverId}.", approverId);
                return StatusCode(502,
                    new { success = false, message = "Leave approval service is currently unavailable." });
            }
        }

        public sealed class LeaveRequestInput
        {
            public int LeaveTypeId { get; set; }
            public DateTime LeaveFrom { get; set; }
            public DateTime LeaveTo { get; set; }
            public string LeaveMode { get; set; } = "Full Day";
            public string? LeaveNote { get; set; }
            public bool AllowBackDated { get; set; }
        }

        private async Task<System.Collections.Generic.List<PublicHolidayRowViewModel>> LoadPublicHolidaysAsync(int year)
        {
            using var response = await SendPublicHolidayRequest(year);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"Public holiday API returned HTTP {(int)response.StatusCode}.");

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = document.RootElement;
            var result = new System.Collections.Generic.List<PublicHolidayRowViewModel>();

            if (root.TryGetProperty("holidays", out var holidays) &&
                holidays.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in holidays.EnumerateArray())
                {
                    var dateText = ReadString(item, "holidayDate");
                    DateTime.TryParse(dateText, CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeLocal, out var holidayDate);

                    result.Add(new PublicHolidayRowViewModel
                    {
                        HolidayTitle = ReadString(item, "holidayTitle"),
                        HolidayDate = holidayDate,
                        DayName = ReadString(item, "dayName"),
                        HolidayType = ReadString(item, "holidayType"),
                        IsFestival = ReadBool(item, "isFestival")
                    });
                }
            }

            return result
                .Where(x => x.HolidayDate != DateTime.MinValue)
                .OrderBy(x => x.HolidayDate)
                .ToList();
        }

        private async Task<HttpResponseMessage> SendPublicHolidayRequest(int year)
        {
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException("IntegrationService:ProfileApiKey is not configured.");

            var http = _httpClientFactory.CreateClient("IntegrationService");
            using var request = new HttpRequestMessage(HttpMethod.Get, $"api/public-holidays/{year}");
            request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
            return await http.SendAsync(request);
        }

        private async Task<HttpResponseMessage> SendLeavesRequest(int employeeId)
        {
            var endpoint = _configuration["IntegrationService:MyLeavesEndpoint"];
            if (string.IsNullOrWhiteSpace(endpoint))
                endpoint = $"api/employee-leaves/{employeeId}";

            var client = _httpClientFactory.CreateClient("IntegrationService");
            var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                request.Dispose();
                throw new InvalidOperationException("IntegrationService:ProfileApiKey is not configured.");
            }

            request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
            var response = await client.SendAsync(request);
            request.Dispose();
            return response;
        }

        private static string ReadString(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
                ? value.ToString() : string.Empty;

        private static decimal ReadDecimal(JsonElement element, string name)
        {
            if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
                return 0m;
            if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
                return number;
            return decimal.TryParse(value.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out number)
                ? number : 0m;
        }

        private static int ReadInt(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : 0;

        private static bool ReadBool(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) &&
            (value.ValueKind == JsonValueKind.True ||
             (value.ValueKind == JsonValueKind.String && bool.TryParse(value.GetString(), out var parsed) && parsed));

        private static DateTime? ReadDate(JsonElement element, string name)
        {
            var text = ReadString(element, name);
            return DateTime.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal, out var date) ? date : (DateTime?)null;
        }
    }
}
