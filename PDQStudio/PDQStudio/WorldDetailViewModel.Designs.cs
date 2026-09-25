using System.Collections.ObjectModel;
using CAD;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;
public sealed partial class WorldDetailViewModel
{
    private readonly DesignsStore _designsStore = new();
    public ObservableCollection<ProjectDesign> Designs { get; } = new();
    public IReadOnlyList<CAD_Model.CAD_ModelTypeEnum> DesignTypes { get; } = Enum.GetValues<CAD_Model.CAD_ModelTypeEnum>();
    [ObservableProperty] private CAD_Model.CAD_ModelTypeEnum _selectedDesignType = CAD_Model.CAD_ModelTypeEnum.Component;
    [ObservableProperty] private string _designName = "";
    [ObservableProperty] private string _designDescription = "";
    [ObservableProperty] private string _designsStatus = "";
    [ObservableProperty] private ProjectDesign? _selectedDesign;

    [RelayCommand]
    public void RefreshDesigns()
    {
        try
        {
            var id = SelectedDesign?.Id;
            var rows = _designsStore.Load(World.WorldId.ToString());
            Designs.Clear();
            foreach (var row in rows) Designs.Add(row);
            SelectedDesign = rows.FirstOrDefault(d => d.Id == id);
            DesignsStatus = rows.Count == 0 ? "No designs have been created for this project." : $"{rows.Count} designs in this project.";
        }
        catch (Exception ex) { DesignsStatus = "Could not load designs: " + ex.Message; }
    }

    [RelayCommand]
    private void CreateDesign()
    {
        try
        {
            var model = new CAD_Model
            {
                Name = string.IsNullOrWhiteSpace(DesignName) ? $"{World.Name} - {SelectedDesignType}" : DesignName.Trim(),
                Description = DesignDescription,
                ModelType = SelectedDesignType,
                CAD_AppName = CAD_Model.CAD_AppEnum.Other,
                FileType = CAD_Model.CAD_FileTypeEnum.other
            };
            var created = _designsStore.Create(World.WorldId.ToString(), model);
            RefreshDesigns();
            SelectedDesign = Designs.FirstOrDefault(d => d.Id == created.Id);
            DesignName = "";
            DesignDescription = "";
            DesignsStatus = $"Created {model.Name}.";
        }
        catch (Exception ex) { DesignsStatus = "Could not create design: " + ex.Message; }
    }
}