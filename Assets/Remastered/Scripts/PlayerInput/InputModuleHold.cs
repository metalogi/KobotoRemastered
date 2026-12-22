// Touch steering: hold the left or right half of the screen (HoldControls, MagnetControls) to go that way.
public class InputModuleHold : InputModule {

    public override float Read() {
        return SideControls.Direction * TouchSettings.Strength;
    }
}
