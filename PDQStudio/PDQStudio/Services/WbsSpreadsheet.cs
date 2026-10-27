using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace PDQStudio.Services;

public sealed record WbsSpreadsheetRow(int Row,string Code,int Level,string Name,string ControlAccount,string? ParentCode);
public static class WbsSpreadsheet
{
    private static readonly XNamespace Main="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static XDocument Xml(ZipArchive zip,string name)
    {
        var entry=zip.GetEntry(name)??throw new InvalidDataException("Spreadsheet is missing "+name);
        if(entry.Length>16*1024*1024)throw new InvalidDataException("Spreadsheet entry is too large.");
        using var stream=entry.Open();using var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});return XDocument.Load(reader);
    }
    private static ZipArchive Open(string file)
    {
        var extension=Path.GetExtension(file);
        if(!File.Exists(file)||(!extension.Equals(".xlsx",StringComparison.OrdinalIgnoreCase)&&!extension.Equals(".xlsm",StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("Choose an existing .xlsx or .xlsm workbook.");
        if(new FileInfo(file).Length>30*1024*1024)throw new InvalidDataException("The workbook exceeds 30 MB.");
        return ZipFile.OpenRead(file);
    }
    public static IReadOnlyList<string> Sheets(string file)
    {using var zip=Open(file);return Xml(zip,"xl/workbook.xml").Descendants(Main+"sheet").Select(x=>(string?)x.Attribute("name")??"").Where(x=>x.Length>0).ToArray();}
    public static IReadOnlyList<WbsSpreadsheetRow> Read(string file,string sheetName)
    {
        using var zip=Open(file);var book=Xml(zip,"xl/workbook.xml");var sheet=book.Descendants(Main+"sheet").SingleOrDefault(x=>(string?)x.Attribute("name")==sheetName)??throw new InvalidDataException("The selected worksheet no longer exists.");
        var id=(string?)sheet.Attribute(Rel+"id")??throw new InvalidDataException("Worksheet relationship is missing.");
        var rels=Xml(zip,"xl/_rels/workbook.xml.rels");var relationship=rels.Root!.Elements().SingleOrDefault(x=>(string?)x.Attribute("Id")==id)??throw new InvalidDataException("Worksheet relationship is invalid.");
        if((string?)relationship.Attribute("TargetMode")=="External")throw new InvalidDataException("External worksheets are not supported.");
        var target=(string?)relationship.Attribute("Target")??"";var path=new Uri(new Uri("https://example.invalid/xl/workbook.xml"),target).AbsolutePath.TrimStart('/');
        if(!path.StartsWith("xl/worksheets/",StringComparison.Ordinal))throw new InvalidDataException("Invalid worksheet location.");
        var strings=zip.GetEntry("xl/sharedStrings.xml") is null?Array.Empty<string>():Xml(zip,"xl/sharedStrings.xml").Descendants(Main+"si").Select(x=>string.Concat(x.Descendants(Main+"t").Select(t=>t.Value))).ToArray();
        string Value(XElement cell)
        {
            var type=(string?)cell.Attribute("t");var raw=cell.Element(Main+"v")?.Value??"";
            if(type=="inlineStr")return string.Concat(cell.Descendants(Main+"t").Select(t=>t.Value));
            if(type=="s")return int.TryParse(raw,out var i)&&i>=0&&i<strings.Length?strings[i]:throw new InvalidDataException("Invalid shared string.");
            if(cell.Element(Main+"f")!=null&&raw.Length==0)throw new InvalidDataException("A formula in columns A–D has no saved result. Recalculate and save the workbook in Excel.");
            return raw;
        }
        var result=new List<WbsSpreadsheetRow>();var seen=new Dictionary<string,int>(StringComparer.Ordinal);
        foreach(var row in Xml(zip,path).Descendants(Main+"row"))
        {
            var number=(int?)row.Attribute("r")??0;if(number<=1)continue;if(number>10000)throw new InvalidDataException("The worksheet exceeds 10,000 rows.");
            var values=new Dictionary<string,string>();
            foreach(var cell in row.Elements(Main+"c"))
            {var address=(string?)cell.Attribute("r")??"";var col=new string(address.TakeWhile(char.IsLetter).ToArray());if(col is "A" or "B" or "C" or "D")values[col]=Value(cell);}
            string Get(string key)=>values.GetValueOrDefault(key,"").Trim();
            var name=Regex.Replace(Get("C"),@"^[\s\u2500-\u257F]+","").Trim();var code=Get("A");var levelText=Get("B");
            if(name.Length==0&&code.Length==0&&levelText.Length==0)continue;
            if(name.Length==0||!Regex.IsMatch(code,@"^[1-9]\d*(?:\.\d+)*$"))throw new InvalidDataException($"Row {number}: enter a WBS number in column A and a description in column C.");
            if(!int.TryParse(levelText,out var level)||level<1||level!=(code=="1.0"?1:code.Split('.').Length))throw new InvalidDataException($"Row {number}: column B must match the number of levels in {code}.");
            if(seen.TryGetValue(code,out var prior))throw new InvalidDataException($"Row {number}: WBS number {code} is duplicated at row {prior}. Store WBS numbers such as 1.10 as text in Excel.");
            var parent=code=="1.0"?null:code.Contains('.')?code[..code.LastIndexOf('.')]:null;
            if(parent=="1"&&!seen.ContainsKey(parent)&&seen.ContainsKey("1.0"))parent="1.0";
            if(parent!=null&&!seen.ContainsKey(parent))throw new InvalidDataException($"Row {number}: parent {parent} must appear before {code}.");
            seen.Add(code,number);result.Add(new(number,code,level,name,Get("D"),parent));
        }
        if(result.Count==0)throw new InvalidDataException("The selected worksheet has no WBS elements in columns A–D.");
        return result;
    }
}
