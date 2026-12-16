using System;
using System.Collections.Generic;
using WebStaffSync.Models;

namespace WebStaffSync.Models
{
    public sealed class AssetAllotmentSaveViewModel
    {
        public int AssetRequestID { get; set; }
        public int CurrentAssetStatusID { get; set; }

        public List<AssetAllotmentSaveItemViewModel> Items { get; set; }
            = new List<AssetAllotmentSaveItemViewModel>();
    }

    public sealed class AssetAllotmentSaveItemViewModel
    {
        public int EmpAssetAllocationID { get; set; }
        public int AssetID { get; set; }
        public int AssetRequestID { get; set; }
        public DateTime IssueDate { get; set; }
        public string IssueCondition { get; set; }
        public string IssueRemarks { get; set; }
    }
}
