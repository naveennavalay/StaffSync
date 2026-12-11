using System;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Http;
using DALStaffSync;
using Newtonsoft.Json;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Employee-scoped My Assets dashboard API.
    /// Employee identity is checked against the authenticated WebStaffSync request
    /// and the employee's client is resolved server-side.
    /// </summary>
    [RoutePrefix("api/employee-assets")]
    public sealed class EmployeeAssetController : ApiController
    {
        [HttpGet, Route("{employeeId:int}")]
        public IHttpActionResult Dashboard(int employeeId)
        {
            if (employeeId <= 0)
                return BadRequest("A valid employee identity is required.");

            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new
                {
                    success = false,
                    message = "The request is not authorised."
                });

            int clientId;
            try
            {
                clientId = new clsEmployeeMaster().GetEmployeeClientID(employeeId);
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Unable to resolve the employee's client.",
                    detail = ex.Message
                });
            }

            if (clientId <= 0)
                return NotFound();

            try
            {
                var dal = new clsAssetRegister();
                var rows = dal.GetEmployeeAssetDashboardInformation(employeeId, clientId);

                var allRows = rows.Rows.Cast<System.Data.DataRow>().Select(row => new
                {
                    empId = ReadInt(row, "EmpID"),
                    assetAllocationId = ReadInt(row, "EmpAssetAllocationID"),
                    assetId = ReadInt(row, "AssetID"),
                    assetCode = ReadString(row, "AssetCode"),
                    assetName = ReadString(row, "AssetName"),
                    assetCategoryName = ReadString(row, "AssetCategoryName"),
                    serialNumber = ReadString(row, "SerialNumber"),
                    modelNumber = ReadString(row, "ModelNumber"),
                    assetTag = ReadString(row, "AssetTag"),
                    issueDate = ReadDate(row, "AllottedDate"),
                    // Analytics-only date: prefer actual allotment date, then approval/request date.
                    analyticsDate = ReadDate(row, "AllottedDate")
                        ?? ReadDate(row, "ApprovedDate")
                        ?? ReadDate(row, "RequestDate"),
                    issueCondition = ReadString(row, "IssueCondition"),
                    issuedBy = ReadInt(row, "IssuedBy"),
                    issueRemarks = ReadString(row, "IssueRemarks"),
                    returnDate = ReadDate(row, "ReturnDate"),
                    returnCondition = ReadString(row, "ReturnCondition"),
                    returnedTo = ReadInt(row, "ReturnedTo"),
                    returnRemarks = ReadString(row, "ReturnRemarks"),
                    //currentAssetStatusId = ReadInt(row, "CurrentAssetStatusID"),
                    //currentAssetStatusName = ReadString(row, "CurrentAssetStatusName"),
                    assetRequestId = ReadInt(row, "AssetRequestID")
                }).ToList();

                // Allocation rows are authoritative for employee assignments.
                // Do not discard an allocation merely because IssueDate is blank;
                // older/imported allocation records may legitimately have no date.
                var assigned = allRows
                    .Where(x => !x.returnDate.HasValue)
                    .ToList();

                var history = allRows
                    .OrderByDescending(x => x.issueDate ?? DateTime.MinValue)
                    .ToList();

                int maintenanceCount = 0;

                var payload = new
                {
                    success = true,
                    employeeId = employeeId,
                    summary = new
                    {
                        totalAssignedAssets = assigned.Count,
                        activeAssets = assigned.Count - maintenanceCount,
                        underMaintenance = maintenanceCount,
                        returnedAssets = history.Count(x => x.returnDate.HasValue)
                    },
                    assignedAssets = assigned,
                    assignmentHistory = history
                };

                var response = new System.Net.Http.HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new System.Net.Http.StringContent(
                        JsonConvert.SerializeObject(payload),
                        Encoding.UTF8,
                        "application/json")
                };
                response.Headers.CacheControl =
                    new System.Net.Http.Headers.CacheControlHeaderValue
                    {
                        NoCache = true,
                        NoStore = true,
                        MustRevalidate = true
                    };
                response.Headers.Pragma.ParseAdd("no-cache");
                return ResponseMessage(response);
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Unable to load employee asset information.",
                    detail = ex.Message
                });
            }
        }

        [HttpGet, Route("pending/{employeeId:int}")]
        public IHttpActionResult PendingRequests(int employeeId)
        {
            if (employeeId <= 0)
                return BadRequest("A valid employee identity is required.");

            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new
                {
                    success = false,
                    message = "The request is not authorised."
                });

            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(employeeId);
                if (clientId <= 0) return NotFound();

                var table = new clsAssetRegister().EmployeeSpecificApprovalPendingAssetList(employeeId);

                var pendingRequests = table
                    .Select(item => new
                    {
                        requestId = item.AssetRequestID,
                        requestReference = item.AssetRequestCode,
                        requestDate = item.AssetRequestDate,
                        requestComments = item.AssetRequestComments,
                        approvalStatus = item.RequestStatus
                    })
                    .ToList();

                return Ok(new { success = true, employeeId, pendingRequests });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Unable to load pending asset requests.",
                    detail = ex.Message
                });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string supplied = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault()
                : null;

            if (String.IsNullOrWhiteSpace(expected)
                || expected == "REPLACE_WITH_A_LONG_RANDOM_SECRET"
                || String.IsNullOrWhiteSpace(supplied))
                return false;

            byte[] a = Encoding.UTF8.GetBytes(expected);
            byte[] b = Encoding.UTF8.GetBytes(supplied);
            if (a.Length != b.Length) return false;

            int difference = 0;
            for (int i = 0; i < a.Length; i++)
                difference |= a[i] ^ b[i];

            return difference == 0;
        }

        private static int ReadInt(System.Data.DataRow row, string name)
        {
            return row[name] == DBNull.Value ? 0 : Convert.ToInt32(row[name]);
        }

        private static string ReadString(System.Data.DataRow row, string name)
        {
            return row[name] == DBNull.Value ? String.Empty : Convert.ToString(row[name]);
        }

        private static DateTime? ReadDate(System.Data.DataRow row, string name)
        {
            return row[name] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row[name]);
        }
    }
}
