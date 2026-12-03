using System.Collections.Generic;
using NUnit.Framework;
using uxmlBidingsGeneratorNs;

public class MergeDevHandlersAndGeneratedCodeTests
{
    private UxmlBindingGenerator _generator;

    private const string PrefsKey = "Test_RootBackground_Prefs";

    [SetUp]
    public void SetUp()
    {
        _generator = new UxmlBindingGenerator();
        PlayerPrefs.DeleteKey(TestPrefsKey);
    }

    [TearDown]
    public void TearDown()
    {
        PlayerPrefs.DeleteKey(TestPrefsKey);
    }

    [Test]
    public void Merge_PreservesDevPart_AndRegeneratesAutoBlock()
    {
        string existingDevBlock =
            "    // <methode:start:OnHealthChanged>\n" +
            "    public void OnHealthChanged(float value)\n" +
            "    {\n" +
            "        // <automatique-value-uptade:start>\n" +
            "        if (_view.OldHealthName != null) _view.OldHealthName.SetValueWithoutNotify(_data.OldHealthName);\n" +
            "        // <automatique-value-uptade:end>\n" +
            "        // <dev-part:start>\n" +
            "        ApplyHealthBar(value);\n" +
            "        // <dev-part:end>\n" +
            "    }\n" +
            "    // <methode:end:OnHealthChanged>";

        var inputs = new List<namedElement>
        {
            new namedElement("Health", "Slider", "float")
        };

        string result = _generator.MergeDevHandlersAndGeneratedCode(existingDevBlock, inputs);

        Assert.That(result, Does.Contain("// <methode:start:OnHealthChanged>"));
        Assert.That(result, Does.Contain("_view.Health.SetValueWithoutNotify(_data.Health);"));
        Assert.That(result, Does.Contain("ApplyHealthBar(value);"));
        Assert.That(result, Does.Contain("// <dev-part:end>"));
        Assert.That(result, Does.Not.Contain("OldHealthName"));
    }

    [Test]
    public void Merge_MarksRemovedInputMethodAsDeprecated_AndKeepsLeftoverCode()
    {
        string existingDevBlock =
            "    // <methode:start:OnRemovedSliderChanged>\n" +
            "    public void OnRemovedSliderChanged(float value)\n" +
            "    {\n" +
            "        // <dev-part:start>\n" +
            "        // <dev-part:end>\n" +
            "    }\n" +
            "    // <methode:end:OnRemovedSliderChanged>\n\n" +
            "    private void CustomHelperMethod()\n" +
            "    {\n" +
            "        // helper manuel hors balise\n" +
            "    }";

        var inputs = new List<namedElement>();

        string result = _generator.MergeDevHandlersAndGeneratedCode(existingDevBlock, inputs);

        Assert.That(result, Does.Contain("// [DEPRECATED] Input absent du UXML"));
        Assert.That(result, Does.Contain("// <methode:start:OnRemovedSliderChanged>"));
        Assert.That(result, Does.Contain("CustomHelperMethod()"));
    }

    [Test]
    public void Merge_ButtonInput_OmitsAutomaticValueUpdateBlock()
    {
        var inputs = new List<namedElement>
        {
            new namedElement("ApplyButton", "Button", "bool")
        };

        string result = _generator.MergeDevHandlersAndGeneratedCode(string.Empty, inputs);

        Assert.That(result, Does.Contain("// <methode:start:OnApplyButtonChanged>"));
        Assert.That(result, Does.Not.Contain("// <automatique-value-uptade:start>"));
        Assert.That(result, Does.Contain("// <dev-part:start>"));
    }

    /*
    ============================================================================================================
            save and load test ( TODO for now test are agnostic to the perfs key id which can actually cause issue)
    ============================================================================================================
    */

    [Test]
    public void Load_WhenKeyDoesNotExist_InitializesDefaultData()
    {
        var controller = CreateControllerWithKey(PrefsKey);

        controller.Load();

        Assert.IsNotNull(controller.Data);
    }

    [Test]
    public void Save_ThenLoad_PersistsSerializableFieldsInPlayerPrefs()
    {
        var writer = CreateControllerWithKey(PrefsKey);
        writer.Data.MasterVolume = 0.75f; // adapter selon un champ sérialisable réel

        writer.Save();

        Assert.IsTrue(PlayerPrefs.HasKey(PrefsKey));

        var reader = CreateControllerWithKey(PrefsKey);
        reader.Load();

        Assert.AreEqual(0.75f, reader.Data.MasterVolume, 0.0001f);
    }

    [Test]
    public void UpdateUi_DoesNotThrow_WhenCalled()
    {
        var controller = CreateControllerWithKey(PrefsKey);

        Assert.DoesNotThrow(() => controller.UpdateUi());
    }
    //TODO find a way to generate the controller and then test without triggregring recomp wich wil stop the test 
    private YourController CreateControllerWithKey(string key)
    {
        // Instancie ou passe la clé de test à ton controller généré
        return new YourController(/* ... */);
    }
}