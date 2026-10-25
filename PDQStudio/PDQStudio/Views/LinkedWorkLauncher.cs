using System.Windows;
using System.Windows.Controls;
using DWM.Shared.Integrations;
using PDQStudio.Services;

namespace PDQStudio.Views;

public static class LinkedWorkLauncher
{
    public static void Show(Window owner,string projectId,string type,string? id,string name)
    {
        if(string.IsNullOrWhiteSpace(id)) {MessageBox.Show(owner,"Save this object before linking productivity items.","Linked Work");return;}
        try {new IntegrationsWindow(projectId,"Project "+projectId,new(IntegrationContext.AppId,projectId,type,id,name)){Owner=owner}.Show();}
        catch(Exception ex){MessageBox.Show(owner,ex.Message,"Linked Work");}
    }
    public static Button Button(Window owner,string projectId,string type,string? id,string name)
    {
        var button=new Button{Content="Linked Work…",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,8,0,8),Padding=new Thickness(12,6,12,6),IsEnabled=!string.IsNullOrWhiteSpace(id)};
        button.Click+=(_,_)=>Show(owner,projectId,type,id,name);return button;
    }
}
