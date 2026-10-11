namespace SysML;

public sealed record OosemTemplateNode(string Id, string Kind, string Name, int X, int Y, string Description = "", string ParentId = "");
public sealed record OosemTemplateLink(string Kind, string Source, string Target, string Name = "");
public sealed record OosemDiagramTemplate(string Step, string SourceName, string Category,
    IReadOnlyList<OosemTemplateNode> Nodes, IReadOnlyList<OosemTemplateLink> Links, string Guidance)
{
    public static OosemDiagramTemplate Build(string kind, string step, string name, string category,
        IReadOnlyDictionary<string,string> values)
    {
        string Value(string token,string fallback) => values.TryGetValue(token,out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;
        var soi=Value("SoI","System of Interest");
        var scope=Value("Node Logical Architecture SubSystem",Value("Component",soi));
        var function=Value("Functional Requirement","Perform required function");
        var context=(string.IsNullOrWhiteSpace(step+name) ? category : step+" "+name).ToLowerInvariant();
        var nodes=new List<OosemTemplateNode>();var links=new List<OosemTemplateLink>();
        void Node(string id,string type,string title,int x,int y,string description="") => nodes.Add(new(id,type,title,x,y,description));
        void Link(string type,string a,string b,string label="") => links.Add(new(type,a,b,label));
        switch(kind)
        {
            case "Requirements":
                Node("need","Requirement",Value("Mission Requirement",soi+" mission requirement"),40,100,"The system shall achieve the stakeholder mission. Replace this illustrative text with measurable acceptance criteria.");
                Node("derived","Requirement",scope+" derived requirement",340,100,"The component shall meet its allocated performance target. Specify a numeric threshold and units.");
                Node("design","Block",scope+" design element",340,320);
                Node("test","TestCase","Verify "+scope+" performance",40,320,"Define stimulus, expected result and acceptance criteria.");
                Link("DeriveReqt","derived","need");Link("Satisfy","design","derived");Link("Verify","test","derived");break;
            case "Block Definition":
                if(context.Contains("specification") || context.Contains("requirements"))
                {
                    Node("system","Block",scope,40,100);
                    Node("requirement","Requirement",scope+" performance requirement",340,100,"The system shall meet its performance threshold under stated operating conditions.");
                    Node("interface","Block",scope+" interface definition",40,320);
                    Link("Satisfy","system","requirement");Link("Association","system","interface","interface contract");
                }
                else if(context.Contains("domain") || context.Contains("as-is") || context.Contains("to-be"))
                {
                    Node("system","Block",soi,340,100);Node("operator","Block","Operator / stakeholder",40,100);
                    Node("external","Block","External system",640,100);Node("environment","Block","Operating environment",340,320);
                    Link("Association","operator","system","operates");Link("Association","system","external","exchanges information");Link("Association","system","environment","operates in");
                }
                else if(context.Contains("input") || context.Contains("output"))
                {
                    Node("system","Block",Value("Enterprise Use Case",function),340,100);
                    Node("input","Block","Input item definition",40,100);Node("output","Block","Output item definition",640,100);
                    Link("Association","input","system","input");Link("Association","system","output","output");
                }
                else
                {
                    var prefix=context.Contains("software")?"Software":context.Contains("data")?"Data":context.Contains("hardware")?"Hardware":context.Contains("physical")?"Physical":context.Contains("procedure")?"Procedure":"Logical";
                    Node("system","Block",scope,340,100);
                    Node("a","Block",prefix+" component A",40,320);Node("b","Block",prefix+" component B",340,320);Node("c","Block",prefix+" component C",640,320);
                    Link("Composition","system","a");Link("Composition","system","b");Link("Composition","system","c");
                }break;
            case "Internal Block":
                var systemContext=context.Contains("context") || context.Contains("operational domain");
                Node("a","Part",systemContext?"operator : Operator":"componentA : "+scope+" A",40,120);
                Node("b","Part",systemContext?"system : "+soi:"componentB : "+scope+" B",340,120);
                Node("c","Part",systemContext?"external : External system":"componentC : "+scope+" C",640,120);
                Link("Connector","a","b","input exchange");Link("Connector","b","c","output exchange");break;
            case "Parametric":
                Node("input","Property","inputValue",40,120,"Specify units, range and measured input.");
                Node("constraint","ConstraintProperty",Value("MoE Name","performance")+" : PerformanceConstraint",340,120,"Illustrative equation: output = input. Replace with the project's analysis relation.");
                Node("output","Property","outputValue",640,120,"Specify units and a pass/fail threshold.");
                nodes.Add(new("parameterIn","ConstraintParameter","input",345,180,"Constraint input parameter","constraint"));
                nodes.Add(new("parameterOut","ConstraintParameter","output",550,180,"Constraint output parameter","constraint"));
                Link("Binding","input","parameterIn");Link("Binding","parameterOut","output");break;
            case "Package":
                var labels=context.Contains("viewpoint")?new[]{soi+" stakeholder view","Requirements view","Architecture view"}:
                    context.Contains("software")?new[]{"Application layer","Service layer","Platform layer"}:
                    context.Contains("data")?new[]{"Domain data","Persistence services","Storage schema"}:
                    context.Contains("hardware")?new[]{"Processing hardware","Sensors and actuators","Power and interfaces"}:
                    new[]{soi+" requirements",soi+" behavior",soi+" architecture"};
                for(int i=0;i<3;i++)Node("p"+i,"Package",labels[i],40+i*300,120);
                Link("Dependency","p0","p1","uses");Link("Dependency","p1","p2","uses");break;
            case "Use Case":
                Node("actor","Actor","Primary operator",40,120);Node("support","Actor","Supporting external system",640,120);
                Node("use","UseCase",Value("Enterprise Use Case",soi+" mission use case"),340,120);
                Node("alt","UseCase","Handle abnormal condition",340,320);
                Link("Association","actor","use");Link("Association","support","use");Link("Extend","alt","use");break;
            case "Activity":
                var actions=context.Contains("set-up")?new[]{"Define modeling scope","Establish conventions","Organize model"}:
                    context.Contains("stakeholder")?new[]{"Identify stakeholders","Capture needs","Validate mission requirements"}:
                    context.Contains("synthesize")?new[]{"Identify alternatives","Allocate logical functions","Evaluate candidate architectures"}:
                    new[]{"Receive inputs",function,"Produce outputs"};
                Node("start","InitialNode","Start",40,140);
                for(int i=0;i<3;i++)Node("a"+i,"OpaqueAction",actions[i],180+i*260,120);
                Node("end","ActivityFinalNode","Complete",980,140);
                Link("ControlFlow","start","a0");Link("ControlFlow","a0","a1");Link("ControlFlow","a1","a2");Link("ControlFlow","a2","end");break;
            case "Sequence":
                Node("actor","Lifeline","operator",40,120);Node("system","Lifeline",scope,340,120);Node("external","Lifeline","supporting subsystem",640,120);
                Link("Message","actor","system","request operation");Link("Message","system","external","perform function");Link("Message","external","system","return result");Link("Message","system","actor","report outcome");break;
            case "State Machine":
                Node("start","Initial","Initial",40,140);Node("idle","State","Standby",180,120);
                Node("active","State",context.Contains("controller")?"Controlling":"Operating",440,120);Node("fault","State","Fault handling",440,340);Node("end","FinalState","Shutdown",760,140);
                Link("Transition","start","idle");Link("Transition","idle","active","start [ready]");Link("Transition","active","idle","mission complete");
                Link("Transition","active","fault","fault detected");Link("Transition","fault","idle","reset [safe]");Link("Transition","idle","end","shutdown");break;
            default: throw new ArgumentException("No native OOSEM template exists for "+kind);
        }
        return new(step,name,category,nodes,links,
            "Illustrative OOSEM starter template. Replace example elements, requirement text and analysis relations with project data. Standard SysML stereotypes are used; no unverified book-specific profile is assumed.");
    }
}
