using System.Collections.Generic;

namespace SysML
{
    public class SysML_SequenceDiagram : SysML_Diagram
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        //
        //  Identification


        //
        //
        //  Owned & Owning Objects
        //
        //  Blocks
        private SysML_Block _Lifeline;
        private SysML_Block _Activation;
        //
        //
        #endregion
        //  *****************************************************************************************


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

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        // SYSML_DIAGRAM CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public SysML_SequenceDiagram()
        {
            Configure("Sequence", DiagramTypeEnum.Sequence);
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region

        public SysML_Block? Lifeline { get; private set; }

        public SysML_Block? Activation { get; private set; }

        public IList<SysML_Line> Messages { get; } = new List<SysML_Line>();

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region

        public SysML_SequenceDiagram SetLifeline(SysML_Block lifeline)
        {
            Lifeline = lifeline;
            return this;
        }

        public SysML_SequenceDiagram SetActivation(SysML_Block activation)
        {
            Activation = activation;
            return this;
        }

        public SysML_Line AddMessage(SysML_Block sender, SysML_Block receiver, string? label = null)
        {
            var message = new SysML_Line(SysML_Line.SysML_LineTypeEnum.Message, sender, receiver, label ?? "Message");
            Messages.Add(message);
            AddLine(message);
            return message;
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
