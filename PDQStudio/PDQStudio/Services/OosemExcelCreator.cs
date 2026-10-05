using System.IO;
using System.Runtime.InteropServices;

namespace PDQStudio.Services;

/// <summary>Uses Excel itself to preserve the Fishbone template's drawing objects.</summary>
public static class OosemExcelCreator
{
    static dynamic Start()
    {
        if(Thread.CurrentThread.GetApartmentState()!=ApartmentState.STA)
            throw new InvalidOperationException("Excel creation requires an STA thread.");
        var type=Type.GetTypeFromProgID("Excel.Application")??throw new InvalidOperationException("Microsoft Excel is not installed.");
        return Activator.CreateInstance(type)??throw new InvalidOperationException("Could not start Excel.");
    }
    public static void Create(string path,OosemTemplate template,string title,IReadOnlyDictionary<string,string> values,string? fishbonePath=null)
    {
        if(!OosemDiagramStore.UsesExcel(template))throw new ArgumentException("This template does not use Excel.");
        if(File.Exists(path))throw new IOException("A workbook already exists at "+path);
        bool fishbone=template.DiagramType.Trim()=="Fishbone";
        fishbonePath??=Path.Combine(AppContext.BaseDirectory,"Spreadsheets","Fishbone Diagram.xlsx");
        if(fishbone&&!File.Exists(fishbonePath))throw new FileNotFoundException("The Fishbone workbook template was not found.",fishbonePath);
        dynamic excel=Start();dynamic? book=null;
        try
        {
            excel.Visible=false;excel.DisplayAlerts=false;
            // Open the template read-only; always SaveAs to a new generated workbook.
            book=fishbone?excel.Workbooks.Open(fishbonePath,0,true):excel.Workbooks.Add(-4167);
            if(!fishbone)
            {
                dynamic sheet=book.Worksheets[1];sheet.Name="Table";sheet.Range["A1"].NumberFormat="@";
                sheet.Cells[1,1]=title;sheet.Range["A1:E1"].Merge();sheet.Range["A1"].Font.Size=18;sheet.Range["A1"].Font.Bold=true;
                var headers=new[]{"ID","Name","Description","Value","Notes"};
                for(int i=0;i<headers.Length;i++)sheet.Cells[3,i+1]=headers[i];
                sheet.ListObjects.Add(1,sheet.Range["A3:E4"],Type.Missing,1).Name="OOSEMTable";
                sheet.Columns[1].ColumnWidth=12;sheet.Columns[2].ColumnWidth=28;
                sheet.Columns[3].ColumnWidth=45;sheet.Columns[4].ColumnWidth=22;sheet.Columns[5].ColumnWidth=45;
                sheet.Range["A3:E4"].WrapText=true;
            }
            dynamic metadata=book.Worksheets.Add(Type.Missing,book.Worksheets[book.Worksheets.Count]);
            string baseName="OOSEM Details",name=baseName;int suffix=2;
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for(int i=1;i<=(int)book.Worksheets.Count;i++)names.Add((string)book.Worksheets[i].Name);
            while(names.Contains(name))name=baseName+" "+suffix++;
            metadata.Name=name;metadata.Cells.NumberFormat="@";
            var rows=new List<(string,string)>{("Title",title),("Category",template.OOSEMCategory),("Step",OosemDiagramStore.Resolve(template.Step,values)),
                ("Name",OosemDiagramStore.Resolve(template.Name,values)),("Diagram type",template.DiagramType),("Notes",OosemDiagramStore.Resolve(template.Notes,values))};
            rows.AddRange(values.Select(v=>(v.Key,v.Value)));
            for(int i=0;i<rows.Count;i++){metadata.Cells[i+1,1]=rows[i].Item1;metadata.Cells[i+1,2]=rows[i].Item2;}
            metadata.Columns[1].ColumnWidth=35;metadata.Columns[2].ColumnWidth=80;metadata.Columns[2].WrapText=true;
            book.Worksheets[1].Activate();
            book.SaveAs(path,51);book.Close(false);book=null;
        }
        finally
        {
            try {if(book is not null)book.Close(false);}finally {excel.Quit();Marshal.FinalReleaseComObject(excel);}
        }
    }
    public static void Open(string path)
    {
        dynamic excel=Start();
        try {excel.Workbooks.Open(path);excel.Visible=true;}
        catch {excel.Quit();throw;}
        finally {Marshal.FinalReleaseComObject(excel);}
    }
}
