using System.Collections.Generic;
using NUnit.Framework;
using uxmlBidingsGeneratorNs;
using UnityEngine;

public class MergeDevHandlersAndGeneratedCodeTests
{
    private UxmlBindingGenerator _generator;

    private const string PrefsKey = "Test_RootBackground_Prefs";


    [SetUp]
    public void SetUp()
    {
        _generator = new UxmlBindingGenerator();
        PlayerPrefs.DeleteKey(PrefsKey);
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
    //TODO  the recursivity need to be tested 
    [Test]
    public void Load_WhenKeyDoesNotExist_InitializesDefaultData()
    {
        var controller = CreateController("AccessibilityController");
        var dataProp = controller.GetType().GetProperty("_data",
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.NonPublic);
        Assert.IsNotNull(dataProp, "Propriété '_data' introuvable sur 'AccessibilityController'.");

        var loadMethod = controller.GetType().GetMethod("Load", System.Type.EmptyTypes);
        loadMethod.Invoke(controller, null);

        Assert.IsNotNull(dataProp.GetValue(controller));
    }
    
    [Test]
    public void Save_ThenLoad_PersistsSerializableFieldsInPlayerPrefs()
    {
        var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic;

        var writer = CreateController("AccessibilityController");
        var dataProp = writer.GetType().GetProperty("_data", flags);
        Assert.IsNotNull(dataProp, "Propriété '_data' introuvable sur 'AccessibilityController'.");

        var saveMethod = writer.GetType().GetMethod("Save", System.Type.EmptyTypes);

        object writerData = dataProp.GetValue(writer);
        Assert.IsNotNull(writerData);

        var field = writerData.GetType().GetField("SubtitlesToggle");
        field.SetValue(writerData, true);

        saveMethod.Invoke(writer, null);

        Assert.IsTrue(UnityEngine.PlayerPrefs.HasKey(PrefsKey));

        var reader = CreateController("AccessibilityController");
        var readerDataProp = reader.GetType().GetProperty("_data", flags);
        var readerLoadMethod = reader.GetType().GetMethod("Load", System.Type.EmptyTypes);

        readerLoadMethod.Invoke(reader, null);

        object readerData = readerDataProp.GetValue(reader);
        bool loadedValue = (bool)readerData.GetType().GetField("SubtitlesToggle").GetValue(readerData);

        Assert.AreEqual(true, loadedValue);
    }


    private System.Reflection.FieldInfo GetMemberField(System.Type type, string fieldName)
    {
        var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.DeclaredOnly;

        System.Type current = type;
        while (current != null)
        {
            var field = current.GetField(fieldName, flags);
            if (field != null)
                return field;

            current = current.BaseType;
        }

        var availableFields = string.Join(", ",
            System.Array.ConvertAll(
                type.GetFields(System.Reflection.BindingFlags.Instance |
                               System.Reflection.BindingFlags.Public |
                               System.Reflection.BindingFlags.NonPublic),
                f => $"{f.Name} ({f.FieldType.Name})"));

        Assert.Fail($"Champ '{fieldName}' introuvable sur '{type.Name}'. Champs disponibles : {availableFields}");
        return null;
    }

    // create the class in memory which does not trigger compilation 
    private object CreateController(string controllerTypeName)
    {
        System.Type controllerType = null;
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            controllerType = asm.GetType(controllerTypeName);
            if (controllerType != null)
                break;
        }

        Assert.IsNotNull(controllerType, $"Type '{controllerTypeName}' introuvable dans les assemblies chargées.");
        var root = new UnityEngine.UIElements.VisualElement();
        return System.Activator.CreateInstance(controllerType, root);
    }

    [TearDown]
    public void TearDown()
    {
        PlayerPrefs.DeleteKey(PrefsKey);
    }
}