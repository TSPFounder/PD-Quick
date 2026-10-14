using System;
using System.Text.Json;
using CAD;

namespace Electrical
{
    public class ElectricalConnector : ElectricalElement
    {
        //  ****************************************************************************************
        //  INITIALIZATIONS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        public enum ConnectorType
        {
            USB = 0,
            HDMI,
            DisplayPort,
            MiniDisplayPort,
            DVI,
            CompositeVideo,
            VGA,
            BNC,
            F_Connector,
            RJ_45,
            RJ_11,
            DB_9,
            DB_25,
            DIN,
            TRS,
            PowerBarrel,
            XT30,
            XT60,
            Deans,
            Anderson,
            JST,
            Other
        }

        public enum USB_ConnectorType
        {
            USB_A = 0,
            USB_B,
            MiniA,
            MiniB,
            MicroA,
            MicroB,
            MicroB_SuperSpeed,
            USB_C,
            USB_3_0_A_SS,
            USB_3_0_B_SS,
            USB_3_0_MicroB_SS,
            None,
            Other
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ELECTRICALCONNECTOR CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public ElectricalConnector()
        {
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Identification
        public String Make { get; set; } = string.Empty;
        public String Model { get; set; } = string.Empty;
        //
        //  Data
        public ConnectorType MyConnectorType { get; set; }
        public USB_ConnectorType MyUSBConnectorType { get; set; }
        public int NumPins { get; set; }
        public CAD_Parameter MaxCurrentRating { get; set; }    //  Amps
        public CAD_Parameter MaxVoltageRating { get; set; }    //  Volts
        public Boolean IsLocking { get; set; }
        public Boolean IsWaterproof { get; set; }
        //
        //  Owned & Owning Objects
        public ElectricalPin CurrentPin { get; set; }
        public List<ElectricalPin> MyPins { get; set; } = new();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  To JSON
        public string ToJson()
        {
            return JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        }
        //
        //  From JSON
        public static ElectricalConnector? FromJson(string json)
        {
            return JsonSerializer.Deserialize<ElectricalConnector>(json);
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  EVENTS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************
    }
}
