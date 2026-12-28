using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Linq;
using System.Text;

namespace DALStaffSync
{
    public class clsSkillsMas
    {
        dbStaffSync.clsSkillsMas objSkillsMas = new dbStaffSync.clsSkillsMas();

        public List<SkillModel> GetSkillList()
        {
            return objSkillsMas.GetSkillList();
        }

        public List<SkillModel> GetAllSkillList()
        {
            return objSkillsMas.GetAllSkillList();
        }

        public List<SkillModel> GetSkillList(string filterText)
        {
            return objSkillsMas.GetSkillList(filterText);
        }

        public int GetSkillByTitle(string SkillTitle)
        {
            int SkillID = 0;

            SkillID = objSkillsMas.GetSkillByTitle(SkillTitle);

            return SkillID;
        }

        public int InsertSkill(string txtSkillCode, string txtSkillTitle, string txtSkillInitial, bool IsActive, bool IsDeleted)
        {
            int affectedRows = 0;

            affectedRows = objSkillsMas.InsertSkill(txtSkillCode, txtSkillTitle, txtSkillInitial, IsActive, IsDeleted);

            return affectedRows;
        }

        public int UpdateSkill(int txtSkillID, string txtSkillCode, string txtSkillTitle, string txtSkillInitial, bool IsActive, bool IsDeleted)
        {
            int affectedRows = 0;

            affectedRows = objSkillsMas.UpdateSkill(txtSkillID, txtSkillCode, txtSkillTitle, txtSkillInitial, IsActive, IsDeleted);

            return affectedRows;
        }

        public int DeleteSkill(int txtSkillID)
        {
            int affectedRows = 0;

            affectedRows = objSkillsMas.DeleteSkill(txtSkillID);

            return affectedRows;
        }
    }
}
