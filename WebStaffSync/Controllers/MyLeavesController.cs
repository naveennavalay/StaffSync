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
                            LeaveType = ReadString(item, "leaveType"),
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
