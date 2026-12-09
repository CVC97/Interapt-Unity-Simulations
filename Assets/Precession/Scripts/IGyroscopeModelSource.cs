// anything that runs a GyroscopeModel (ModuleGyroscopeController; the frozen original's GyroscopeController did too);
// views like VectorDisplay only need the model, not the controller behind it
public interface IGyroscopeModelSource {
    GyroscopeModel Model { get; }
}
