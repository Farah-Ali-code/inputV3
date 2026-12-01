#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using System.Runtime.CompilerServices;
using UnityEditor.Experimental.GraphView;


//TODO redo the whole path thing ( especialy template for them to be like the child parent tree ) et séparer les template uxml du code générer plzzzz

[assembly: InternalsVisibleTo("Tests")]
namespace uxmlBidingsGeneratorNs
{


    enum MvcType
    {
        Controller,
        View,
        Data
    }

    public class UxmlBindingGenerator
    {
        private string TargetedUxmlRelativePath = "";

        private string rootUxmlFullPath;
        private string rootDirFullPath;
        private String templateFolderPath;

        private bool isRootUxml;

        private VisualElement currentRootVisualElement;

        // Dictionnaire associant le nom UXML de l'input à son Type C# concret (ex: "VoiceVolumeSlider" -> typeof(Slider)).
        // Source doc Unity BaseField<T> : https://docs.unity.com/en-us/engine/6000.5/script-reference/unityengine/uielements/basefield1
        private static Dictionary<string, Type> visualElementTypesByName = new Dictionary<string, Type>(StringComparer.Ordinal);


        // unity require a static methode 
        [MenuItem("Tools/UI Toolkit/Generate Bindings From Selected UXML")]
        public static void GenerateFromSelectedUxml()
        {
            var generator = new UxmlBindingGenerator();
            generator.Run();
        }
        /* TODO utilisé if (element is TemplateContainer templateContainer) + mainMenuContentWindow.Children() au lieu des path a la con
        */
        private void Run()
        {
            if (string.IsNullOrWhiteSpace(TargetedUxmlRelativePath))
            {
                string selectedFullPath = PathHelpers.GetSelectedUxmlFullPath();
                // Convertit en chemin relatif au projet (ex. "Assets/MainMenu/MainMenu.uxml")
                TargetedUxmlRelativePath = PathHelpers.GetPathFromRootDirProject(selectedFullPath);

                rootUxmlFullPath = PathHelpers.GetFullPath(TargetedUxmlRelativePath);
                rootDirFullPath = Path.GetDirectoryName(rootUxmlFullPath);

                templateFolderPath = Path.Combine(rootDirFullPath, "pageTemplate");

                if (!Directory.Exists(templateFolderPath))
                {
                    Debug.LogWarning($"no template folder detected at : {templateFolderPath}");
                }
            }
            string targetFullPath = PathHelpers.GetFullPath(TargetedUxmlRelativePath);
            if (!File.Exists(targetFullPath))
            {
                Debug.LogWarning("Fichier target introuvable : " + targetFullPath);
                return;
            }

            // set current rootvisual element of current uxml
            VisualTreeAsset asset = Selection.activeObject as VisualTreeAsset;
            if (asset != null)
            {
                TemplateContainer instanceRoot = asset.Instantiate();
                currentRootVisualElement = instanceRoot.childCount > 0 ? instanceRoot[0] : instanceRoot;
            }
            string sectionNameClean = NamingConventionHelpers.ExtractSectionName(currentRootVisualElement.name);
            string uiLauncherCode = BuilduiLauncher(sectionNameClean);
            string uiLauncherOutputPath = Path.Combine(rootDirFullPath, "uiLauncher.cs");

            File.WriteAllText(uiLauncherOutputPath, uiLauncherCode, Encoding.UTF8);
            ProcessCurrentTarget(currentRootVisualElement);
        }

        public readonly struct namedElement
        {
            public readonly string ElementName;
            public readonly string unityType;
            public readonly string valueCSharpType;

            public namedElement(string ElementName, string unityType, string valueCSharpType)
            {
                this.ElementName = ElementName;
                this.unityType = unityType;
                this.valueCSharpType = valueCSharpType;
            }
        }
        private void ProcessCurrentTarget(VisualElement rootVisualElementOfTarget)
        {
            // TargetedUxmlRelativePath is constant
            string dirOfCurrentUxml = Path.GetDirectoryName(TargetedUxmlRelativePath);

            List<VisualElement> childsUxml = new List<VisualElement>();
            CollectOwnVisualElements(rootVisualElementOfTarget, rootVisualElementOfTarget, childsUxml);
            List<namedElement> namedElements = new List<namedElement>();
            Debug.Log($"[Debug] Before loop - childsUxml count: {childsUxml.Count}");
            foreach (VisualElement child in childsUxml)
            {
                if (child is TemplateContainer)
                    continue;

                if (string.IsNullOrWhiteSpace(child.name))
                    continue;

                if (UxmlHelpers.IsInputVisualElement(child, out string cSharpValueType))
                {
                    if (HasDefaultUnityName(child.name))
                    {
                        Debug.Log("there is an input with missing name of type" + child.GetType());
                    }
                    else
                    {
                        Debug.Log($"child.name : {child.name}");
                        string elementName = child.name;
                        string unityType = child.GetType().Name; // ex. "Button", "Slider", "Toggle"
                        namedElements.Add(new namedElement(elementName, unityType, cSharpValueType));
                    }
                }
            }

            // --- Chemins de sortie & génération ---
            string sectionName = rootVisualElementOfTarget.name;
            //TODO check if deprecated then remoove
            string sectionNameClean = NamingConventionHelpers.ExtractSectionName(rootVisualElementOfTarget.name);
            //TODO deprecated 
            //string className = NamingConventionHelpers.ToPascalCase(baseFileName) ;
            string outputDir;
            if (isRootUxml)
            {
                outputDir = Path.GetDirectoryName(TargetedUxmlRelativePath);
            }
            else
            {
                outputDir = Path.Combine(Path.GetDirectoryName(TargetedUxmlRelativePath), "pageTemplate");
            }

            string viewDir = Path.Combine(outputDir, MvcType.View.ToString());
            string controllerDir = Path.Combine(outputDir, MvcType.Controller.ToString());
            string dataDir = Path.Combine(outputDir, MvcType.Data.ToString());

            Directory.CreateDirectory(viewDir);
            Directory.CreateDirectory(controllerDir);
            Directory.CreateDirectory(dataDir);

            string viewOutputPath = Path.Combine(viewDir, $"{sectionNameClean}.{MvcType.View}.Generated.cs");
            string binderOutputPath = Path.Combine(controllerDir, $"{sectionNameClean}.{MvcType.Controller}.Generated.cs");
            string dataOutputPath = Path.Combine(dataDir, $"{sectionNameClean}.{MvcType.Data}.Generated.cs");

            string controllerTypeName = $"{sectionNameClean + MvcType.Controller}";

            string viewCode = BuildView(dirOfCurrentUxml, sectionNameClean + MvcType.View, controllerTypeName, namedElements);
            string controllerCode = BuildController(rootVisualElementOfTarget, dirOfCurrentUxml, sectionNameClean, sectionNameClean + MvcType.View, namedElements);
            string dataClassCode = BuildDataClass(dirOfCurrentUxml, sectionNameClean + MvcType.Data, namedElements);

            File.WriteAllText(viewOutputPath, viewCode, Encoding.UTF8);
            File.WriteAllText(binderOutputPath, controllerCode, Encoding.UTF8);
            File.WriteAllText(dataOutputPath, dataClassCode, Encoding.UTF8);

            isRootUxml = false;

            // File.WriteAllText(dataOutputPath, dataCode, Encoding.UTF8);
            //pour chaque template a chaque étage de l'arbre appeler process target avec le visual element en question 
            foreach (VisualElement element in rootVisualElementOfTarget.Query<TemplateContainer>().ToList())
            {
                if (element == rootVisualElementOfTarget) continue;
                ProcessCurrentTarget(element);
            }
            AssetDatabase.Refresh();
            Debug.Log($"[UxmlBindingGenerator] Généré : {viewOutputPath}, {binderOutputPath} & {dataOutputPath}");
        }

        /*
        unity make some visualement itself on certain input i have to discard them to only keep the important one*/
        public static bool HasDefaultUnityName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;

            string trimmed = name.Trim();
            return trimmed.StartsWith("unity_", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("unity-", StringComparison.OrdinalIgnoreCase);
        }
        private static void CollectOwnVisualElements(VisualElement current, VisualElement root, List<VisualElement> results)
        {
            if (current == null) return;

            foreach (VisualElement child in current.Children())
            {
                // Si c'est un sous-template imbriqué, on s'arrête là : on n'entre pas dedans
                if (child is TemplateContainer)
                    continue;

                results.Add(child);
                CollectOwnVisualElements(child, root, results);
            }
        }

        /* replace all of the generated part of the code 
        and only add!! specifique empty function of input if they are not already declared */
        private string MergeDevHandlersAndGeneratedCode(
        string existingDevBlock,
        List<namedElement> currentInputElements)
        {
            var activeMethodNames = new HashSet<string>(StringComparer.Ordinal);
            var expectedMethods = new List<(string MethodName, string Signature, string ValueTypeName)>();

            foreach (var item in currentInputElements)
            {
                string pascalName = NamingConventionHelpers.ToPascalCase(item.ElementName);
                string methodName = $"On{pascalName}Changed";
                string valueTypeName = item.valueCSharpType;

                activeMethodNames.Add(methodName);
                expectedMethods.Add((methodName, $"public void {methodName}({valueTypeName} value)", valueTypeName));
            }

            var sb = new StringBuilder();
            var alreadyPresent = new HashSet<string>(StringComparer.Ordinal);

            if (!string.IsNullOrWhiteSpace(existingDevBlock))
            {
                /* Détecte les méthodes On...Changed déjà présentes  est suis les cas suivant 
                nomMethode V = est présent | nomMethode= X est pas présent 
                nomMethode V + inputField X = // [deprecated]
                nomMethode X + inputField X =  ? pas sensé arrivé 
                nomMethode X + inputField V = creer la fonction 
                nomMethode V + inputField V = rien ou redéclare avec la bonne déclaration  
                */
                var lines = existingDevBlock.Replace("\r\n", "\n").Split('\n');
                var methodRegex = new System.Text.RegularExpressions.Regex(@"\b(On[A-Za-z0-9_]+Changed)\s*\(");
                bool nextMethodDeprecated = false;

                foreach (var rawLine in lines)
                {
                    string line = rawLine;
                    var match = methodRegex.Match(line);

                    if (match.Success && line.Contains("private void"))
                    {
                        string existingMethodName = match.Groups[1].Value;
                        alreadyPresent.Add(existingMethodName);

                        if (!activeMethodNames.Contains(existingMethodName) && !nextMethodDeprecated)
                        {
                            sb.AppendLine("    // [DEPRECATED] Input absent du UXML");
                            nextMethodDeprecated = true;
                        }
                    }
                    else if (line.TrimStart().StartsWith("// [DEPRECATED]"))
                    {
                        nextMethodDeprecated = true;
                    }
                    else if (!string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith("//"))
                    {
                        nextMethodDeprecated = false;
                    }
                    sb.AppendLine(line.TrimEnd('\r'));
                }
            }
            // Ajoute les nouvelles méthodes / redéclare ou marque dépracated selon les cas précédent 
            foreach (var expected in expectedMethods)
            {
                if (alreadyPresent.Contains(expected.MethodName)) continue;
                if (sb.Length > 0 && !sb.ToString().EndsWith("\n\n")) sb.AppendLine();
                sb.AppendLine($"    {expected.Signature}");
                sb.AppendLine("    {");
                sb.AppendLine("    }");
            }
            return sb.ToString().TrimEnd('\r', '\n');
        }
        /*===================================================================================================
                                    build output file function 
        */
        private static string BuildView(
        string originalUxmlPath,
        string className,
        string controllerTypeName,
        List<namedElement> elements)
        {

            var inputList = elements.ToList();

            var propertiesSb = new StringBuilder();
            var bindQueriesSb = new StringBuilder();
            var bindInputsSb = new StringBuilder();
            var bindTemplatesSb = new StringBuilder();
            var bindInputEventsSb = new StringBuilder();

            propertiesSb.AppendLine($"    public VisualElement root {{ get; private set; }}");

            foreach (namedElement input in inputList)
            {
                string safeName = NamingConventionHelpers.cleanUpSpecialChar(input.ElementName);
                string propName = NamingConventionHelpers.ToPascalCase(safeName);

                namedElement item = new namedElement(safeName, input.unityType, input.valueCSharpType);

                propertiesSb.AppendLine($"    public {item.unityType} {propName} {{ get; private set; }}");
                bindQueriesSb.AppendLine($"        {propName} = root.Q<{item.unityType}>(\"{input.ElementName}\");");
                bindInputsSb.AppendLine($"        if ({propName} != null) InputFieldsByName[\"{input.ElementName}\"] = {propName};");

                bool isButton = item.unityType == "Button" || item.unityType == "RepeatButton";
                //TODO make propre support for button (name of click btn func)
                if (isButton)
                {
                    bindInputEventsSb.AppendLine($"        if ({propName} != null)");
                    bindInputEventsSb.AppendLine($"        {{");
                    bindInputEventsSb.AppendLine($"            {propName}.clicked += () =>");
                    bindInputEventsSb.AppendLine($"            {{");
                    //TODO temporarly cut off to put back for the futur dev using the framework
                    bindInputEventsSb.AppendLine($"            //    _controller.OnInputChanged(\"{input.ElementName}\", null);");
                    bindInputEventsSb.AppendLine($"                _controller.On{propName}Changed(null);");
                    bindInputEventsSb.AppendLine($"            }};");
                    bindInputEventsSb.AppendLine($"        }}");
                }
                else
                {
                    bindInputEventsSb.AppendLine($"        {propName}?.RegisterValueChangedCallback(evt =>");
                    bindInputEventsSb.AppendLine($"        {{");
                    bindInputEventsSb.AppendLine($"            _controller.OnInputChanged(\"{input.ElementName}\", evt.newValue);");
                    bindInputEventsSb.AppendLine($"            _controller.On{propName}Changed(evt.newValue);");
                    bindInputEventsSb.AppendLine($"        }});");
                }
            }

            string template = $@"// <auto-generated>
    // Généré depuis : {originalUxmlPath}
    // </auto-generated>
    using System;
    using System.Collections.Generic;
    using UnityEngine.UIElements;

    public class {className}
    {{
        private {controllerTypeName} _controller;

    __PROPERTIES__
        public Dictionary<string, VisualElement> InputFieldsByName {{ get; }} = new Dictionary<string, VisualElement>(StringComparer.Ordinal);

        public void SetController({controllerTypeName} controller)
        {{
            _controller = controller;
        }}

        public void Bind(VisualElement root)
        {{
            if (root == null) return;
            this.root= root;
            InputFieldsByName.Clear();

            __BIND_QUERIES__
            __BIND_INPUTS__
            __BIND_TEMPLATES__    

            BindInputEvents();
        }}

        public void BindInputEvents()
        {{
            if (_controller == null) return;

    __BIND_INPUT_EVENTS__    }}
    }}
    ";

            return template
                .Replace("__PROPERTIES__", propertiesSb.ToString())
                .Replace("__BIND_QUERIES__", bindQueriesSb.ToString())
                .Replace("__BIND_INPUTS__", bindInputsSb.ToString())
                .Replace("__BIND_TEMPLATES__", bindTemplatesSb.ToString())
                .Replace("__BIND_INPUT_EVENTS__", bindInputEventsSb.ToString());
        }


        private static string GetCodeBetweenTag(string content, string startTag, string endTag)
        {
            if (string.IsNullOrEmpty(content) || string.IsNullOrEmpty(startTag) || string.IsNullOrEmpty(endTag))
                return "";

            int startIndex = content.IndexOf(startTag, StringComparison.Ordinal);
            if (startIndex < 0)
                return "";

            startIndex += startTag.Length;
            int endIndex = content.IndexOf(endTag, startIndex, StringComparison.Ordinal);
            if (endIndex < 0)
                return "";

            return content.Substring(startIndex, endIndex - startIndex);
        }

        private string GetExistingDevBlock(string className, MvcType mvcType)
        {
            if (string.IsNullOrWhiteSpace(className) || string.IsNullOrWhiteSpace(rootDirFullPath))
                return "";

            string fileName = className + mvcType.ToString().ToLower() + "Generated.cs";
            string mvcFolder = mvcType.ToString().ToLowerInvariant();

            string[] candidatePaths =
            {
            Path.Combine(rootDirFullPath, fileName),
            Path.Combine(rootDirFullPath, "pageTemplate", "generated", mvcFolder, fileName)
        };

            string existingPath = candidatePaths.FirstOrDefault(File.Exists);
            if (string.IsNullOrEmpty(existingPath))
                return "";

            string content = File.ReadAllText(existingPath, Encoding.UTF8);
            return GetCodeBetweenTag(content, "// --- DEV START ---", "// --- DEV END ---");
        }

        //TODO remove deprecated args 
        private string BuildController(
        VisualElement rootElementOfCurrentTarget,
        string originalUxmlPath,
        string className,
        string viewTypeName,
        List<namedElement> elements)
        {

            var fieldNamesSb = new StringBuilder();
            var distinctValueTypes = new HashSet<string>(StringComparer.Ordinal);
            /*
            deprecated list of input it has no reason to be in the controller
            // attribute of the controller class
            foreach (var item in elements)
            {
                string valueType = string.IsNullOrWhiteSpace(item.valueCSharpType) ? "object" : item.valueCSharpType;
                if (valueType != "object")
                {
                    distinctValueTypes.Add(valueType);
                }
                fieldNamesSb.Append($@"        ""{item.ElementName}"",");
            }
            */

            var buffersSb = new StringBuilder();
            var bufferBranchesSb = new StringBuilder();
            var clearBuffersSb = new StringBuilder();

            var saveBlocksSb = new StringBuilder();
            var loadBlocksSb = new StringBuilder();

            foreach (string valType in distinctValueTypes)
            {
                string bufferField = UxmlHelpers.GetControllerBufferFieldName(valType);
                if (bufferField == null) continue;
                buffersSb.Append($@"    public readonly Dictionary<string, {valType}> {bufferField} = new Dictionary<string, {valType}>(StringComparer.Ordinal);");

                bufferBranchesSb.Append($@"        if (typeof(T) == typeof({valType}) && newValue is {valType} {valType}Val)
            {{
                {bufferField}[name] = {valType}Val;
                return;
            }}                     ");

                clearBuffersSb.Append($@"        {bufferField}.Clear();");
                saveBlocksSb.Append(UxmlHelpers.BuildPlayerPrefsSaveBlock(valType, bufferField));
                loadBlocksSb.Append(UxmlHelpers.BuildPlayerPrefsLoadBlock(valType, bufferField));
            }

            string visibilityBlock = UxmlHelpers.BuildVisibilityMethodsBlock();
            //TODO manage overwrite ( it's currently not overwriting precedent chidl instanciation)
            //check why is there no template detected
            StringBuilder childInstantiations = new StringBuilder();
            List<TemplateContainer> templateList = new List<TemplateContainer>();
            CollectTemplateContainers(rootElementOfCurrentTarget, templateList);
            foreach (VisualElement element in templateList)
            {
                string celanSectionName = NamingConventionHelpers.ExtractSectionName(element.name);
                if (element is TemplateContainer templateContainer)
                {
                    string sectionName = NamingConventionHelpers.ExtractSectionName(templateContainer.name);
                    string controllerName = sectionName + MvcType.Controller.ToString();
                    childInstantiations.AppendLine($"_childControllers.Add(\"{templateContainer.name}\", new {controllerName}(nameToRootChildVisualElement[\"{templateContainer.name}\"]));");
                }
            }
            // TODO may not work because we arn't using path  plz implement dynamic search of a given file to not generate 10K file + gather the dev part already done 
            string existingDevBlock = GetExistingDevBlock(NamingConventionHelpers.GetChildControllerTypeName(className), MvcType.Controller);
            string mergedHandlers = MergeDevHandlersAndGeneratedCode("", elements);

            string template = $@"// <auto-generated>
    // Généré depuis : {originalUxmlPath}
    // </auto-generated>
    using System;
    using System.Collections.Generic;
    using UnityEngine.UIElements;
    using UnityEngine;

    public class {NamingConventionHelpers.GetChildControllerTypeName(className)} :IUISectionController
    {{
        private {NamingConventionHelpers.GetChildViewTypeName(className)} _view;
        /* IsShown doeas not directly means if the element is shown are not because the update of the attribute can be bypasse in certain 
         situation ex: parent hidden the child wil maintain it's internal state but will be hidden regardless*/
        public bool IsShown {{ get; private set; }}

        public {NamingConventionHelpers.GetChildDataTypeName(className)} _data {{ get; private set; }}

        public static readonly HashSet<string> InputFieldNames = new HashSet<string>(StringComparer.Ordinal)
        {{
            {fieldNamesSb}    
        }};
        // visibility methode need to itarate on them they need to be an array
        public static readonly Dictionary<string, IUISectionController> _childControllers = new Dictionary<string, IUISectionController>();
        
        {buffersSb}
        

        public {NamingConventionHelpers.GetChildControllerTypeName(className)}(VisualElement rootVisualElement)
        {{
            _view = new {NamingConventionHelpers.GetChildViewTypeName(className)}();
            _view.SetController(this);
            _view.Bind(rootVisualElement);
            initAndCreateChildren();
            _data = new {NamingConventionHelpers.GetChildDataTypeName(className)}();
        }}

        public void initAndCreateChildren(){{
         Dictionary<string,VisualElement> nameToRootChildVisualElement =new System.Collections.Generic.Dictionary<string, VisualElement>();
            foreach (VisualElement element in _view.root.Query<TemplateContainer>().ToList())
            {{ 
                if (element is TemplateContainer templateContainer)
                {{
                    nameToRootChildVisualElement[element.name] = element;
                }}
            }}
            {childInstantiations}
            
        }}
        public void OnInputChanged<T>(string name, T newValue)
        {{
            if (string.IsNullOrWhiteSpace(name)) return;
            {bufferBranchesSb}
        }}

        public void ClearInputBuffers()
        {{
            {clearBuffersSb}    
        }}
    //TODO for now it save evry descendent may neeed to chang that 
    public void SaveToPlayerPrefs(string keyPrefix = ""{NamingConventionHelpers.GetChildControllerTypeName(className)}"")
        {{
            string prefix = string.IsNullOrWhiteSpace(keyPrefix) ? """" : keyPrefix + ""_"";
            {saveBlocksSb}        PlayerPrefs.Save();
        }}
    
    //TODO for now it save evry descendent may neeed to chang that 
    public void LoadFromPlayerPrefs(string keyPrefix = ""{NamingConventionHelpers.GetChildControllerTypeName(className)}"")
        {{
            string prefix = string.IsNullOrWhiteSpace(keyPrefix) ? """" : keyPrefix + ""_"";
            {loadBlocksSb}    
        }}
    // manage visiblity and instansiation of childs 
    /*
    ============================================================================================================================================
                                                visibility and child visibility section 
    ============================================================================================================================================
    */
    {visibilityBlock}

        // <dev-handlers:start>
    {mergedHandlers}
        // <dev-handlers:end>
    }}
    ";

            return template;
        }

        private static void CollectTemplateContainers(VisualElement current, List<TemplateContainer> results)
        {
            if (current == null) return;

            foreach (VisualElement child in current.Children())
            {
                if (child is TemplateContainer templateContainer)
                {
                    results.Add(templateContainer);
                }

                // Descend dans les enfants, même si 'child' est ou n'est pas un TemplateContainer
                CollectTemplateContainers(child, results);
            }
        }

        private static string BuildDataClass(
        string originalUxmlPath,
        string className,
        List<namedElement> elements)
        {
            var inputElements = elements.ToList();
            var distinctValueTypes = new HashSet<string>(StringComparer.Ordinal);

            foreach (var item in inputElements)
            {
                string valueType = string.IsNullOrWhiteSpace(item.valueCSharpType) ? "object" : item.valueCSharpType;
                if (valueType != "object" && UxmlHelpers.GetDataBufferFieldName(valueType) != null)
                {
                    distinctValueTypes.Add(valueType);
                }
            }

            var fieldsSb = new StringBuilder();
            var branchesSb = new StringBuilder();
            var clearsSb = new StringBuilder();


            foreach (string valType in distinctValueTypes)
            {
                string bufferField = UxmlHelpers.GetDataBufferFieldName(valType);

                fieldsSb.Append($@"    public readonly Dictionary<string, {valType}> {bufferField} = new Dictionary<string, {valType}>(StringComparer.Ordinal);
");

                branchesSb.Append($@"        if (typeof(T) == typeof({valType}) && newValue is {valType} {valType}Val)
        {{
            {bufferField}[name] = {valType}Val;
            return;
        }}
");

                clearsSb.Append($@"        {bufferField}.Clear();
");

            }

            string template = $@"// <auto-generated>
// Généré depuis : {originalUxmlPath}
// </auto-generated>
using System;
using System.Collections.Generic;
using UnityEngine;

public class {className}
{{
//it goes slightly faster to have an aray for each type instead of object 
{fieldsSb}
    public void OnInputChanged<T>(string name, T newValue)
    {{
        if (string.IsNullOrWhiteSpace(name)) return;

{branchesSb}    }}

    public void Clear()
    {{
{clearsSb}    }}


}}
";

            return template;
        }

        private static string BuilduiLauncher(string sectionName)
        {
            return $@"using UnityEngine;
            using UnityEngine.UIElements;
            using UnityEngine.InputSystem;
            using System.Collections.Generic;
            using System.Collections;
            
            public class uiLauncher : MonoBehaviour
            {{
                private {NamingConventionHelpers.GetChildControllerTypeName(sectionName)} rootControllerClass;
                private bool isMenuOpen = false;
            
                private void Awake(){{
                }}

                private void OnEnable()
                {{
                    UIDocument rootUxml = GetComponent<UIDocument>();

                    if (rootUxml == null)
                        return;

                    VisualElement rootVisualElement = rootUxml.rootVisualElement;
                    if (rootVisualElement == null)
                        return;

                    // init controller and data and view of root uxml
                    rootControllerClass = new {NamingConventionHelpers.GetChildControllerTypeName(sectionName)}(rootUxml.rootVisualElement);
                }}

                public void OnToggleMenu(InputAction.CallbackContext context){{
                    // On ne réagit qu'à la phase ""Performed"" pour éviter les doublons (Started/Canceled)
                    if (!context.performed) return;
                    Debug.Log(""toggleMenu"");

                    if(isMenuOpen){{
                        rootControllerClass.Show();
                    }}else{{
                        rootControllerClass.Hide();
                    }}
                    isMenuOpen = !isMenuOpen;
                }}
            }}
            ";
        }
    }

}
#endif