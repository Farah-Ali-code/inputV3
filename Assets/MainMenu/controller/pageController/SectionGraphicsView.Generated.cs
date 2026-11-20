using UnityEngine.UIElements;

public partial class SectionGraphicsView
{
    public VisualElement SectionGraphics { get; private set; }
    public DropdownField QualityPresetDropdown { get; private set; }
    public DropdownField AntiAliasingDropdown { get; private set; }
    public Toggle MotionBlurToggle { get; private set; }
    public Slider ScreenShakeSlider { get; private set; }

    public void Bind(VisualElement root)
    {
        if (root == null) return;

        SectionGraphics = root.Q<VisualElement>("SectionGraphics");
        QualityPresetDropdown = root.Q<DropdownField>("QualityPresetDropdown");
        AntiAliasingDropdown = root.Q<DropdownField>("AntiAliasingDropdown");
        MotionBlurToggle = root.Q<Toggle>("MotionBlurToggle");
        ScreenShakeSlider = root.Q<Slider>("ScreenShakeSlider");
    }
}