// Touch steering: the thumb slider on the HUD (TouchSlider), analogue up to full tilt.
public class InputModuleSwipe : InputModule {

    public override float Read() {
        return TouchSlider.Value;
    }
}
