using System.Windows.Controls;

namespace PDQStudio.Views
{
    public partial class WorldDetailView : UserControl
    {
        private void OnshapeDesign_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (DataContext is not ViewModels.WorldDetailViewModel { SelectedDesign: { } design } model)
                return;

            var kind = design.Model.ModelType switch
            {
                CAD.CAD_Model.CAD_ModelTypeEnum.Component or CAD.CAD_Model.CAD_ModelTypeEnum.Body => CAD.Onshape.OnshapeElementKind.PartStudio,
                CAD.CAD_Model.CAD_ModelTypeEnum.Assembly => CAD.Onshape.OnshapeElementKind.Assembly,
                CAD.CAD_Model.CAD_ModelTypeEnum.Drawing => CAD.Onshape.OnshapeElementKind.Drawing,
                _ => (CAD.Onshape.OnshapeElementKind?)null
            };
            var owner = System.Windows.Window.GetWindow(this);
            try
            {
                var store = new Services.DesignsStore();
                new OnshapeWindow(design.Model.Name ?? "Design", kind, design.Model.OnshapeModel, reference =>
                {
                    store.SetOnshapeModel(model.World.WorldId.ToString(), design.Id, reference);
                    model.RefreshDesigns();
                }) { Owner = owner }.ShowDialog();
            }
            catch (System.Exception ex)
            {
                System.Windows.MessageBox.Show(owner, ex.Message, "Onshape");
            }
        }

        private void ExportVisualization_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (DataContext is not ViewModels.WorldDetailViewModel model) return;
            try { new ExportVisualizationWindow(model.World) { Owner = System.Windows.Window.GetWindow(this) }.ShowDialog(); }
            catch (System.Exception ex) { System.Windows.MessageBox.Show(System.Windows.Window.GetWindow(this), ex.Message, "Export Visualization Package"); }
        }

        private void OpenLinkedWork_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (DataContext is not ViewModels.WorldDetailViewModel vm) return;
            try { new IntegrationsWindow(vm.World.WorldId.ToString(), vm.World.Name) { Owner = System.Windows.Window.GetWindow(this) }.Show(); }
            catch (System.Exception ex) { System.Windows.MessageBox.Show(ex.Message, "Linked Work"); }
        }
        public WorldDetailView()
        {
            InitializeComponent();
        }

        private void OpenFacility_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (DataContext is ViewModels.WorldDetailViewModel vm)
                try { new UnrealFacilityWindow(vm.World.WorldId, vm.World.Name) { Owner = System.Windows.Window.GetWindow(this) }.ShowDialog(); vm.QueueProjectHierarchyRefresh(); }
                catch (System.Exception ex) { System.Windows.MessageBox.Show(ex.Message, "Manufacturing Facility"); }
        }
        private void WbsTab_Selected(object sender, System.Windows.RoutedEventArgs e)
        {
            if (ReferenceEquals(e.OriginalSource, sender) && DataContext is ViewModels.WorldDetailViewModel model)
                model.RefreshWbs();
        }

        private void CreateOosemDiagram_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (DataContext is not ViewModels.WorldDetailViewModel vm) return;
            try
            {
                new OosemDiagramWindow(vm.World.WorldId, vm.World.Name, vm.SelectedSysMlProject)
                { Owner = System.Windows.Window.GetWindow(this) }.ShowDialog();
                vm.RefreshSysMlProjects();
            }
            catch (System.Exception ex) { System.Windows.MessageBox.Show(ex.Message, "Create OOSEM Diagram"); }
        }

        private void SysMlTab_Selected(object sender, System.Windows.RoutedEventArgs e)
        {
            // ListBox selection also bubbles here; only refresh when this tab becomes selected.
            if (ReferenceEquals(e.OriginalSource, sender) && DataContext is ViewModels.WorldDetailViewModel model)
                model.RefreshSysMlProjects();
        }
    }
}
