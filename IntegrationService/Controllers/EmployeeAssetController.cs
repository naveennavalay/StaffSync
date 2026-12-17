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

                // IMPORTANT:
                // EmployeeSpecificApprovalPendingAssetList already returns the
                // pending request DETAIL rows (AssetRequestDetailID, AssetID,
                // AssetCode, AssetName, AssetCategoryName, AssetRequestQty, etc.).
                // Do not reload them from getAssetInformationOfAnAssetRequest:
                // that method returns allocation information and can be empty
                // for requests that are still awaiting approval.
                var pendingDetailRows = new clsAssetRegister()
                    .EmployeeSpecificApprovalPendingAssetList(employeeId);

                var requestGroups = pendingDetailRows
                    .GroupBy(item => item.AssetRequestID)
                    .ToList();

                var pendingRequests = pendingDetailRows
                    .Select(item => new
                    {
                        requestId = item.AssetRequestID,
                        requestReference = item.AssetRequestCode,
                        requestDate = item.AssetRequestDate,
                        firstApprovalDate = item.FirstApprovalDate,
                        requestComments = item.AssetRequestComments,
                        approvalStatus = Convert.ToString(item.RequestStatus),
                        assetCode = item.AssetCode,
                        assetName = item.AssetName,
                        assetCategory = item.AssetCategoryName,
                        requestedQuantity = Convert.ToDecimal(item.AssetRequestQty),
                        // ApproverCode/ApproverName identify the approver currently
                        // holding this request. Place them in the matching approval
                        // stage columns; the non-current stage remains blank.
                        firstApproverCode = (Convert.ToString(item.RequestStatus) ?? String.Empty)
                            .IndexOf("First", StringComparison.OrdinalIgnoreCase) >= 0
                                ? Convert.ToString(item.ApproverCode) : String.Empty,
                        firstApproverName = (Convert.ToString(item.RequestStatus) ?? String.Empty)
                            .IndexOf("First", StringComparison.OrdinalIgnoreCase) >= 0
                                ? Convert.ToString(item.ApproverName) : String.Empty,
                        secondApproverCode = (Convert.ToString(item.RequestStatus) ?? String.Empty)
                            .IndexOf("Second", StringComparison.OrdinalIgnoreCase) >= 0
                                ? Convert.ToString(item.ApproverCode) : String.Empty,
                        secondApproverName = (Convert.ToString(item.RequestStatus) ?? String.Empty)
                            .IndexOf("Second", StringComparison.OrdinalIgnoreCase) >= 0
                                ? Convert.ToString(item.ApproverName) : String.Empty
                    })
                    .ToList();

                int distinctRequestCount = pendingDetailRows
                    .Select(item => item.AssetRequestCode)
                    .Where(code => !String.IsNullOrWhiteSpace(code))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count();

                return Ok(new
                {
                    success = true,
                    employeeId,
                    distinctRequestCount,
                    pendingRequests
                });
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

        public sealed class AssetRequestCreateModel
        {
            public DateTime RequestDate { get; set; }
            public string Comments { get; set; }
            public System.Collections.Generic.List<AssetRequestCreateItem> Items { get; set; }
        }
        public sealed class AssetRequestCreateItem
        {
            public int AssetId { get; set; }
            public decimal RequestQuantity { get; set; }
        }

        [HttpGet, Route("available/{employeeId:int}")]
        public IHttpActionResult AvailableAssets(int employeeId)
        {
            if (employeeId <= 0) return BadRequest("A valid employee identity is required.");
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." });
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(employeeId);
                if (clientId <= 0) return NotFound();
                var assets = new clsAssetsInfo().getAssetsInfoList(clientId)
                    .Select(a => new {
                        assetId = a.AssetID,
                        assetCode = a.AssetCode,
                        assetName = a.AssetName,
                        categoryName = a.AssetCategoryName,
                        availableQuantity = a.OutstandingQuantity
                    }).ToList();
                return Ok(new { success = true, assets });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Unable to load available assets.", detail = ex.Message });
            }
        }

        [HttpPost, Route("request/{employeeId:int}")]
        public IHttpActionResult CreateAssetRequest(int employeeId, [FromBody] AssetRequestCreateModel model)
        {
            if (employeeId <= 0) return BadRequest("A valid employee identity is required.");
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." });
            if (model == null || model.Items == null || model.Items.Count == 0)
                return BadRequest("Select at least one asset.");
            if (model.RequestDate == DateTime.MinValue || model.RequestDate.Date > DateTime.Today)
                return BadRequest("Enter a valid request date.");

            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(employeeId);
                if (clientId <= 0) return NotFound();

                var selectedEmployee = new clsEmployeeMaster().GetSelectedEmployeeInfo(employeeId);
                int reportingManagerId = selectedEmployee.EmpRepManID;
                var personalInfo = new clsEmployeePersonalInfo().GetEmpPersonalPersonalInfo(employeeId);
                int personalInfoId = personalInfo.PersonalInfoID;
                if (reportingManagerId <= 0 || personalInfoId <= 0)
                    return BadRequest("Employee personal information or reporting manager could not be resolved.");

                var assetDal = new clsAssetsInfo();
                var assetRegisterDal = new clsAssetRegister();
                var available = assetDal.getAssetsInfoList(clientId).ToDictionary(x => x.AssetID);

                foreach (var item in model.Items)
                {
                    if (item.AssetId <= 0 || item.RequestQuantity <= 0)
                        return BadRequest("Every selected asset must have a request quantity greater than zero.");
                    if (!available.ContainsKey(item.AssetId))
                        return BadRequest("One or more selected assets are not available for this client.");
                    if (item.RequestQuantity > Convert.ToDecimal(available[item.AssetId].OutstandingQuantity))
                        return BadRequest("Requested quantity exceeds available quantity for " + available[item.AssetId].AssetName + ".");
                }

                int requestId = assetDal.InsertAssetRequestInfo("", true, false, personalInfoId,
                    employeeId, model.RequestDate.Date, "Asset Request", false, model.RequestDate.Date,
                    reportingManagerId, false, "Asset Request", false);
                if (requestId <= 0)
                    return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Unable to create the asset request header." });

                foreach (var item in model.Items)
                {
                    var asset = available[item.AssetId];
                    int detailId = assetDal.InsertAssetRequestDetailInfo(requestId, item.AssetId,
                        item.RequestQuantity, employeeId, model.RequestDate.Date, "Asset Request",
                        false, model.RequestDate.Date, reportingManagerId, false, "Asset Request", false);
                    if (detailId <= 0)
                        return Content(HttpStatusCode.InternalServerError, new { success = false, requestId, message = "The request header was created, but an asset detail could not be saved. Please contact support before retrying." });

                    int registerId = assetRegisterDal.InsertAssetRegisterInfo(item.AssetId,
                        model.RequestDate.Date, 0, item.RequestQuantity, 0, item.RequestQuantity,
                        "Rq", "By " + asset.AssetName + " - Request", requestId);
                    if (registerId <= 0)
                        return Content(HttpStatusCode.InternalServerError, new { success = false, requestId, message = "The request detail was saved, but its asset register entry could not be created. Please contact support before retrying." });
                }

                string employeeName = UserNameForAssetRequest(employeeId);
                string employeeCode = EmployeeCodeForAssetRequest(employeeId);
                string requestCode = "ASR-REQ-" + requestId.ToString().PadLeft(4, '0');
                string description = "New Asset request raised from employee code: \"" + employeeCode +
                    "\" and employee name: \"" + employeeName + "\".";

                // These existing dbStaffSync classes are the implementations called by the WinForms workflow.
                new DALStaffSync.clsAuditLog().InsertAuditLog(employeeId, requestId,
                    "Asset Request - \"" + requestCode + "\" Raised by Employee Code : \"" +
                    employeeCode + "\" and Employee Name : \"" + employeeName + "\".",
                    "Insert", employeeName, "AssetRequestNewUpdates", clientId);

                new DALStaffSync.clsAppUserTasks().InsertUserTask(DateTime.Now, requestId,
                    employeeId, reportingManagerId, description, "Initiated",
                    DateTime.Now.AddDays(7), "AssetNewRequest");

                return Ok(new { success = true, requestId, requestCode, message = "Asset request saved successfully. Request Code: " + requestCode });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Unable to save the asset request.", detail = ex.Message });
            }
        }

        private string UserNameForAssetRequest(int employeeId)
        {
            var employee = new clsEmployeeMaster().GetSelectedEmployeeInfo(employeeId);
            return employee == null ? employeeId.ToString() : Convert.ToString(employee.EmpName);
        }
        private string EmployeeCodeForAssetRequest(int employeeId)
        {
            var employee = new clsEmployeeMaster().GetSelectedEmployeeInfo(employeeId);
            return employee == null ? employeeId.ToString() : Convert.ToString(employee.EmpCode);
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
