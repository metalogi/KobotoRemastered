using UnityEngine;

// Touch steering: hold the left or right half of the screen (HoldControls, MagnetControls) to go that way,
// easing in (InputRamp).
public class InputModuleHold : InputModule {

    readonly InputRamp ramp = new InputRamp();

    // Called once every physics step.
    public override float Read() {
        return ramp.Next(SideControls.Direction, Time.fixedDeltaTime) * TouchSettings.Strength;
    }
}
