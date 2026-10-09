using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;

public class ControlDynamicsTests
{
    [Fact]
    public void PlantUsesExactFirstOrderResponseAndReset()
    {
        var plant = new Plant { Gain = 2, TimeConstantSeconds = 2, InitialOutput = 1 };
        plant.Reset();
        Assert.Equal(1, plant.Output);
        Assert.Equal(4, plant.CalculateSteadyStateOutput(2));
        Assert.Equal(1.5, plant.CalculateDerivative(2));
        Assert.Equal(4 - 3 * Math.Exp(-0.5), plant.Step(2, 1), 10);
        plant.Reset();
        Assert.Equal(1, plant.Output);
    }

    [Fact]
    public void PlantAppliesLimitsBiasDisturbanceAndEnable()
    {
        var plant = new Plant { InputMaximum = 2, OutputMaximum = 3, OutputBias = 1, Disturbance = 1 };
        Assert.Equal(3, plant.CalculateSteadyStateOutput(100));
        Assert.Equal(3, plant.Step(100, 10));
        plant.IsEnabled = false;
        Assert.Equal(3, plant.Step(-100, 1));
    }

    [Theory]
    [InlineData(Controller.ControlModeEnum.P, 6)]
    [InlineData(Controller.ControlModeEnum.PI, 9)]
    [InlineData(Controller.ControlModeEnum.PD, 6)]
    [InlineData(Controller.ControlModeEnum.PID, 9)]
    [InlineData(Controller.ControlModeEnum.Manual, 7)]
    public void ControllerModesProduceExpectedCommand(Controller.ControlModeEnum mode, double expected)
    {
        var controller = new Controller { ControlMode = mode, Setpoint = 5, ProportionalGain = 2,
            IntegralGain = 1, DerivativeGain = 4, ManualOutput = 7 };
        Assert.Equal(expected, controller.Update(2, 1));
        Assert.Equal(mode == Controller.ControlModeEnum.PI || mode == Controller.ControlModeEnum.PID ? 3 : 0,
            controller.IntegralTerm);
    }

    [Fact]
    public void DerivativeUsesMeasurementAndFilterWithoutSetpointKick()
    {
        var controller = new Controller { ControlMode = Controller.ControlModeEnum.PD,
            ProportionalGain = 0, DerivativeGain = 2, DerivativeFilterTimeSeconds = 1 };
        Assert.Equal(0, controller.Update(2, 1));
        controller.Setpoint = 100;
        Assert.Equal(0, controller.Update(2, 1));
        Assert.Equal(-2, controller.Update(4, 1));
    }

    [Fact]
    public void AntiWindupPreventsAccumulationAndAllowsRecovery()
    {
        var controller = new Controller { Setpoint = 10, IntegralGain = 1, OutputMinimum = -1, OutputMaximum = 1 };
        for (var i = 0; i < 100; i++) Assert.Equal(1, controller.Update(0, 1));
        Assert.Equal(0, controller.IntegralTerm);
        controller.Setpoint = -0.2;
        Assert.Equal(-0.4, controller.Update(0, 1), 10);
        Assert.Equal(-0.2, controller.IntegralTerm, 10);
        controller.AntiWindupEnabled = false;
        controller.Setpoint = 10;
        controller.Update(0, 1);
        Assert.Equal(9.8, controller.IntegralTerm, 10);
    }

    [Fact]
    public void ControllerHandlesDirectionDeadbandDisableAndReset()
    {
        var controller = new Controller { Setpoint = 5, ControlDirection = Controller.ControlDirectionEnum.Reverse,
            Deadband = 0.1, IntegralGain = 1 };
        Assert.Equal(0, controller.CalculateError(5.05));
        Assert.Equal(-6, controller.Update(2, 1));
        controller.IsEnabled = false;
        Assert.Equal(-6, controller.Update(5, 1));
        controller.Reset();
        Assert.Equal(0, controller.Output);
        Assert.Equal(0, controller.IntegralTerm);
        Assert.False(controller.HasPreviousMeasurement);
    }

    [Fact]
    public void FeedbackLoopConvergesToSetpoint()
    {
        var plant = new Plant();
        var controller = new Controller { Setpoint = 1, ProportionalGain = 2, IntegralGain = 1 };
        for (var i = 0; i < 3000; i++) plant.Step(controller.Update(plant.Output));
        Assert.InRange(plant.Output, 0.999, 1.001);
    }

    [Fact]
    public void InvalidInputsFailWithoutChangingState()
    {
        var plant = new Plant();
        Assert.Throws<ArgumentOutOfRangeException>(() => plant.Step(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => plant.Step(double.NaN, 1));
        Assert.Equal(0, plant.Output);
        plant.TimeConstantSeconds = -1;
        Assert.Throws<ArgumentException>(() => plant.ValidateConfiguration());
        var controller = new Controller();
        Assert.Throws<ArgumentOutOfRangeException>(() => controller.Update(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => controller.Update(double.NaN, 1));
        Assert.False(controller.HasPreviousMeasurement);
        controller.OutputMinimum = 10;
        controller.OutputMaximum = 1;
        Assert.Throws<ArgumentException>(() => controller.ValidateConfiguration());
    }

    [Fact]
    public void PlantAndControllerRoundTripThroughTablesAndSystemJson()
    {
        var directory = Path.Combine(Path.GetTempPath(), "control-dynamics-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var store = new SystemsLibraryStore(Path.Combine(directory, "test.db"));
            var system = new SE_System { Name = "Control loop" };
            store.SaveNew(system, "project");
            var plant = new Plant { Name = "Motor", Gain = 2, TimeConstantSeconds = 3, OutputUnits = "rpm" };
            var controller = new Controller("Speed", Controller.ControllerTypeEnum.ElectronicSpeed)
                { Setpoint = 100, IntegralGain = 2, OutputMaximum = 10 };
            store.SaveNewListItem("project", system, "Plants", plant);
            controller.ControlledPlantId = plant.ID!;
            controller.Update(99, 0.1);
            store.SaveNewListItem("project", system, "Controllers", controller);
            var restoredPlant = Assert.IsType<Plant>(Assert.Single(store.LoadListItems("Plants")).Model);
            Assert.Equal(3, restoredPlant.TimeConstantSeconds);
            Assert.Equal("rpm", restoredPlant.OutputUnits);
            var restoredController = Assert.IsType<Controller>(Assert.Single(store.LoadListItems("Controllers")).Model);
            Assert.Equal(plant.ID, restoredController.ControlledPlantId);
            Assert.Equal(controller.IntegralTerm, restoredController.IntegralTerm);
            Assert.Equal(controller.Output, restoredController.Output);
            var fromJson = Assert.IsType<SE_System>(ObjectPropertyColumns.DeserializeObject(
                File.ReadAllText(store.GetJsonPath(system.ID!)), typeof(SE_System)));
            Assert.Equal(2, Assert.Single(fromJson.Plants).Gain);
            Assert.Equal(100, Assert.Single(fromJson.Controllers).Setpoint);
        }
        finally { Directory.Delete(directory, true); }
    }
}
