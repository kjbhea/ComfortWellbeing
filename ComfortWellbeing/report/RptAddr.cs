using ComfortWellbeing;
using DevExpress.XtraReports.Parameters;
using DevExpress.XtraReports.UI;
//using Org.BouncyCastle.Asn1.CryptoPro;
using System;
using System.Collections;
using System.ComponentModel;
using System.Drawing;

namespace PrintPatientAddr
{
    public partial class RptAddr : DevExpress.XtraReports.UI.XtraReport
    {
        public RptAddr()
        {
            InitializeComponent();
        }
        
        public RptAddr(PatientDto param)
        {
            InitializeComponent();
            SetParameters(param);
        }

        private void SetParameters(PatientDto param)
        {
            this.Parameters.Add(new Parameter
            {
                Name = "ADDR",
                Type = typeof(string),
                Value = param.ADDR
            });

            this.Parameters.Add(new Parameter
            {
                Name = "ADDRDTL",
                Type = typeof(string),
                Value = param.ADDRDTL
            });

            this.Parameters.Add(new Parameter
            {
                Name = "PTKORNM",
                Type = typeof(string),
                Value = param.PtKorNm
            });

            this.Parameters.Add(new Parameter
            {
                Name = "TEL",
                Type = typeof(string),
                Value = string.Concat("( ", param.TEL, " )")
            });
        }
    }
}
