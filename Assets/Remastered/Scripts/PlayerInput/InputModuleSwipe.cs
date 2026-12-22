// Touch steering: the thumb slider on the HUD (TouchSlider), analogue up to the set strength.
public class InputModuleSwipe : InputModule {

    public override float Read() {
        return TouchSlider.Value * TouchSettings.Strength;
    }
}
