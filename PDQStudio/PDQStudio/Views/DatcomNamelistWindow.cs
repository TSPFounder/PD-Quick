using CAD;
using DATCOM;
using PDQStudio.Services;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PDQStudio.Views;

internal sealed class DatcomNamelistWindow : Window
{
    public DATCOM_Namelist Value { get; }
    public DatcomNamelistWindow(DATCOM_Namelist item)
    {
        var holder=new DATCOM_Model { ID=Guid.NewGuid().ToString(),Name="Draft" };holder.Namelists.Add(item);
        Value=DatcomModelSerialization.Clone(holder).Namelists[0];
        Title="Edit "+Value.GetType().Name.Replace("DATCOM_","");Width=760;Height=700;MinWidth=500;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("DwmShellBrush");
        var grid=new Grid {Margin=new Thickness(24)};grid.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition {Height=new GridLength(1,GridUnitType.Star)});grid.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
        grid.Children.Add(new TextBlock {Text=Title,FontSize=24,Foreground=Brushes.White,Margin=new Thickness(0,0,0,12)});
        var body=new StackPanel();var apply=new List<Action>();
        void Label(string text) => body.Children.Add(new TextBlock {Text=text,Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,4)});
        foreach(var p in Value.GetType().GetProperties(BindingFlags.Public|BindingFlags.Instance).Where(p=>p.DeclaringType!=typeof(DATCOM_Namelist) && p.GetIndexParameters().Length==0 && p.GetMethod is not null))
        {
            if(p.PropertyType==typeof(CAD_Parameter) && p.GetValue(Value) is CAD_Parameter parameter)
            {
                Label(p.Name+(!string.IsNullOrEmpty(parameter.Name)?" ("+parameter.Name+")":""));
                if(parameter.Value is null){body.Children.Add(new TextBlock {Text="No typed value is configured for this parameter.",Foreground=Brushes.Salmon});continue;}
                var original=parameter.Value.ToString();var field=new TextBox {Text=original};body.Children.Add(field);
                apply.Add(()=>{if(field.Text==original)return;if(!parameter.Value.TrySetFromString(field.Text))throw new ArgumentException(p.Name+": enter a valid "+parameter.Value.ValueType+" value.");});
            }
            else if(p.PropertyType==typeof(List<CAD_Parameter>) && p.GetValue(Value) is List<CAD_Parameter> items && p.SetMethod is not null)
            {
                Label(p.Name+" (comma-separated values; new entries are decimal numbers)");
                var original=string.Join(", ",items.Select(x=>x.Value?.ToString()??""));var field=new TextBox {Text=original,TextWrapping=TextWrapping.Wrap};body.Children.Add(field);
                apply.Add(()=>{
                    if(field.Text==original)return;
                    var texts=string.IsNullOrWhiteSpace(field.Text)?Array.Empty<string>():field.Text.Split(',').Select(x=>x.Trim()).ToArray();
                    var replacement=new List<CAD_Parameter>();
                    for(var i=0;i<texts.Length;i++)
                    {
                        if(texts[i].Length==0)throw new ArgumentException(p.Name+": empty entries are not allowed.");
                        if(i<items.Count)
                        {
                            var existing=items[i];if(existing.Value is null || !existing.Value.TrySetFromString(texts[i]))throw new ArgumentException(p.Name+": invalid value at position "+(i+1));replacement.Add(existing);
                        }
                        else
                        {
                            if(!double.TryParse(texts[i],NumberStyles.Float,CultureInfo.InvariantCulture,out var n) || !double.IsFinite(n))throw new ArgumentException(p.Name+": new entries must be finite decimal numbers.");
                            replacement.Add(CAD_Parameter.CreateDoubleParameter(p.Name,n));
                        }
                    }
                    p.SetValue(Value,replacement);
                });
            }
            else if(p.SetMethod?.IsPublic==true && CadPropertyEditing.IsScalar(p.PropertyType))
            {
                var field=new CadPropertyFields(p.Name,p.PropertyType,()=>p.GetValue(Value),v=>p.SetValue(Value,v),showFusionActions:false);body.Children.Add(field.View);apply.Add(field.Apply);
            }
        }
        var scroller=new ScrollViewer {Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRow(scroller,1);grid.Children.Add(scroller);
        var footer=new StackPanel();var error=new TextBlock {Foreground=Brushes.Salmon,TextWrapping=TextWrapping.Wrap};footer.Children.Add(error);
        var buttons=new WrapPanel {Margin=new Thickness(0,12,0,0)};var save=new Button {Content="Save",IsDefault=true,Style=(Style)Application.Current.FindResource("PrimaryButtonStyle"),Margin=new Thickness(0,0,8,0)};
        save.Click+=(_,_)=>{try{foreach(var action in apply)action();DialogResult=true;}catch(Exception ex){error.Text=ex.Message;}};
        buttons.Children.Add(save);buttons.Children.Add(new Button {Content="Cancel",IsCancel=true,Style=(Style)Application.Current.FindResource("GhostButtonStyle")});footer.Children.Add(buttons);Grid.SetRow(footer,2);grid.Children.Add(footer);Content=grid;
    }
}
