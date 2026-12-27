using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Linq;
using System.Text;

namespace DALStaffSync
{
    public class clsEduQalification
    {
        dbStaffSync.clsEduQalification objEduQalification = new dbStaffSync.clsEduQalification();

        public List<EduQualTitleModel> GetEduQualMasList()
        {
            return objEduQalification.GetEduQualMasList();
        }

        public List<EduQualTitleModel> GetEduQualMasList(string filterText)
        {
            return objEduQalification.GetEduQualMasList(filterText);
        }

        public string GetEduQualByID(int intEduQualID)
        {
            string selectedEduQualTitle = "";
            
            selectedEduQualTitle = objEduQalification.GetEduQualByID(intEduQualID);

            return selectedEduQualTitle;
        }

        public int GetEduQualByTitle(string EduQualTitle)
        {
            int selectedEduQualID = 0;
            
            selectedEduQualID = objEduQalification.GetEduQualByTitle(EduQualTitle);

            return selectedEduQualID;
        }

        public int InsertEduQual(string txtEduQualCode, string txtEduQualTitle, string txtEduQualInitial, bool IsActive, bool IsDeleted)
        {
            int affectedRows = 0;
            
            affectedRows = objEduQalification.InsertEduQual(txtEduQualCode, txtEduQualTitle, txtEduQualInitial, IsActive, IsDeleted);

            return affectedRows;
        }

        public int UpdateEduQual(int txtEduQualID, string txtEduQualCode, string txtEduQualTitle, string txtEduQualInitial, bool IsActive, bool IsDeleted)
        {
            int affectedRows = 0;
            
            affectedRows = objEduQalification.UpdateEduQual(txtEduQualID, txtEduQualCode, txtEduQualTitle, txtEduQualInitial, IsActive, IsDeleted);

            return affectedRows;
        }


        public int GetEmployeeCountByEduQualID(int eduQualID)
        {
            return objEduQalification.GetEmployeeCountByEduQualID(eduQualID);
        }

        public int DeleteEduQual(int txtEduQualID)
        {
            int affectedRows = 0;
            
            affectedRows = objEduQalification.DeleteEduQual(txtEduQualID);

            return affectedRows;
        }
    }
}
