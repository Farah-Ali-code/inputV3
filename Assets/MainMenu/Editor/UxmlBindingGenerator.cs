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


 enum MvcType
    {
        Controller,
        View,
        Data
    }

public class UxmlBindingGenerator
{
    private static Dictionary<string, Type> visualElementTypesByName = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
    private string defaultSrcUxml = "Assets/MainMenu/MainMenu.uxml";
    private string TargetedUxmlRelativePath = "";

    private string rootUxmlFullPath ;
    private string rootDirFullPath ;

    private readonly HashSet<string> processedUxmlPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private String templateFolderPath;

    private sealed class TemplateRefInfo
    {
        public string PropertyName;
        public string TemplateKey;
        public string ResolvedUxmlPath;
    }
    
   

    // unity require a static methode 
    [MenuItem("Tools/UI Toolkit/Generate Bindings From Selected UXML")]
    public static void GenerateFromSelectedUxml()
    {
        var generator = new UxmlBindingGenerator();
        generator.Run();
    }

    private void Run()
    {
        if(string.IsNullOrWhiteSpace(TargetedUxmlRelativePath)){
            string selectedFullPath = GetSelectedUxmlFullPath();
            // Convertit en chemin relatif au projet (ex. "Assets/MainMenu/MainMenu.uxml")
            TargetedUxmlRelativePath = GetPathFromRootDirProject(selectedFullPath);

            rootUxmlFullPath = GetFullPath(TargetedUxmlRelativePath);
            rootDirFullPath = Path.GetDirectoryName(rootUxmlFullPath);

            templateFolderPath = Path.Combine(rootDirFullPath, "pageTemplate");

            if (!Directory.Exists(templateFolderPath)){
                Debug.LogWarning($"no template folder detected at : {templateFolderPath}");
            }
        }
        string targetFullPath = GetFullPath(TargetedUxmlRelativePath);
        if (!File.Exists(targetFullPath)){
            Debug.LogWarning("Fichier target introuvable : " + targetFullPath);
            return;
        }
        ProcessCurrentTarget();
    }
    private void ProcessCurrentTarget(){
        string dirOfCurrentUxml = Path.GetDirectoryName(TargetedUxmlRelativePath);
        Debug.Log($"Traitement de {TargetedUxmlRelativePath} dans {dirOfCurrentUxml}");

        XDocument doc = XDocument.Load(TargetedUxmlRelativePath);
        if (doc.Root == null) return;
        
        // 1. Balises <Template> (et <Instance>)
        List<String> templatesPaths = ExtractTemplateReferencesPath(doc);

        // 2. Éléments ayant un attribut name="..." (dont ceux commençant par "Section")
        var namedElements = doc.Descendants()
        .Where(el =>
        {
            string local = el.Name.LocalName;
            if (local == "Template" || local == "Instance") return false;
            XAttribute nameAttr = el.Attribute("name");
            return nameAttr != null && !string.IsNullOrWhiteSpace(nameAttr.Value);
        })
        .Select(el => (
            ElementName: el.Attribute("name").Value.Trim(),
            ResolvedType: ResolveElementType(el)
        ))
        .GroupBy(x => x.ElementName)
        .Select(g => g.First())
        .ToList();

        // --- Chemins de sortie & génération ---
        string baseFileName = Path.GetFileNameWithoutExtension(TargetedUxmlRelativePath);
        string sectionName = ExtractSectionName(baseFileName);
        string className = ToPascalCase(baseFileName) ;
       // Normalise les séparateurs pour éviter les faux négatifs sur ==
        string normalizedCurrentDir = Path.GetFullPath(dirOfCurrentUxml).TrimEnd('/', '\\');
        string normalizedRootDir = Path.GetFullPath(rootDirFullPath).TrimEnd('/', '\\');

        // Si on est sur le dossier du UXML racine, on reste dans rootDirFullPath ; sinon dans pageTemplate/generated
        string outputDir = string.Equals(normalizedCurrentDir, normalizedRootDir, StringComparison.OrdinalIgnoreCase)
            ? normalizedRootDir
            : Path.Combine(normalizedRootDir, "pageTemplate", "generated");

        string viewDir = Path.Combine(outputDir, MvcType.View.ToString().ToLowerInvariant());
        string controllerDir = Path.Combine(outputDir, MvcType.Controller.ToString().ToLowerInvariant());
        string dataDir = Path.Combine(outputDir, MvcType.Data.ToString().ToLowerInvariant());

        Directory.CreateDirectory(viewDir);
        Directory.CreateDirectory(controllerDir);
        Directory.CreateDirectory(dataDir);

        string binderBaseName = baseFileName.StartsWith("Section", StringComparison.OrdinalIgnoreCase)
            ? ToPascalCase(baseFileName)
            : "Section" + ToPascalCase(sectionName);

        string viewOutputPath = Path.Combine(viewDir, $"{className}.View.Generated.cs");
        string binderOutputPath = Path.Combine(controllerDir, $"{binderBaseName}.Controller.Generated.cs");
        string dataOutputPath = Path.Combine(dataDir, $"{binderBaseName}.Data.Generated.cs");

        string controllerTypeName = $"{binderBaseName}Controller";
        string viewCode = buildGeneratedView(dirOfCurrentUxml, className+"View", controllerTypeName,namedElements);
        string binderCode = BuildControllerClass(dirOfCurrentUxml, className+"Controller", namedElements);
        // string dataCode = BuildDataClass(dirOfCurrentUxml, binderBaseName, namedElements);

        File.WriteAllText(viewOutputPath, viewCode, Encoding.UTF8);
        File.WriteAllText(binderOutputPath, binderCode, Encoding.UTF8);
        // File.WriteAllText(dataOutputPath, dataCode, Encoding.UTF8);

        foreach (string template in templatesPaths)
        {
            TargetedUxmlRelativePath = GetPathFromRootDirProject(template);
            ProcessCurrentTarget();
        }

        AssetDatabase.Refresh();
        Debug.Log($"[UxmlBindingGenerator] Généré : {viewOutputPath}, {binderOutputPath} & {dataOutputPath}");
    }
/*
===================================================================================================
                            helper path func 
*/
        private string GetFullPath(string pathFromRootProjectDir)
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, pathFromRootProjectDir.TrimStart('/', '\\'));
    }
    private string GetPathFromRootDirProject(string fullPath)
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.GetRelativePath(projectRoot, fullPath);
    }

    private string GetSelectedUxmlFullPath()
    {
        if (Selection.activeObject == null){
            return null;
        }

        string relativePath = AssetDatabase.GetAssetPath(Selection.activeObject);
        if (string.IsNullOrWhiteSpace(relativePath) ||
            !relativePath.EndsWith(".uxml", StringComparison.OrdinalIgnoreCase)){
            return null;
        }
        return GetFullPath(relativePath);
    }

/*
===================================================================================================
                            uxml helper func 
*/
    /* extract list of template name out of the document  */
    private List<String> ExtractTemplateReferencesPath(XDocument doc)
    {
        var results = new List<String>();

        foreach (XElement el in doc.Descendants())
        {
            string local = el.Name.LocalName;
            if (local != "Template" && local != "Instance") continue;

            string nameAttr = el.Attribute("name")?.Value?.Trim();
            string candidatePath = Path.Combine(templateFolderPath, nameAttr + ".uxml");
            if (File.Exists(candidatePath))
            {
                results.Add(candidatePath);
            }
            else
            {
                Debug.LogError("the following template existe in the uxml :"+nameAttr
                +" but there is corresponding template in :"+templateFolderPath+
                "\n because the template is detected it may just not be in the right folder ");
            }
        }
        return results;
    }

    /*  (template in uxml are just uxml but in another file so you can have a cleaner code )
    this function search the corresponding uxml file of the template ( must be in the same dire as the uxml that contain the template )*/
    private static string ResolveTemplateUxmlPath(string srcAttr, string fallbackKey, string templateUxmlPath){
        if (!string.IsNullOrEmpty(srcAttr)){
            string cleanSrc = srcAttr.Replace('\\', '/');
            if (File.Exists(cleanSrc))return cleanSrc;

            string relativeCandidate = templateUxmlPath;
            if (File.Exists(relativeCandidate))return relativeCandidate;

            string fileNameOnly = Path.GetFileNameWithoutExtension(cleanSrc);
            string inPageTemplate = FindInPageTemplateFolder(fileNameOnly, templateUxmlPath);
            if (!string.IsNullOrEmpty(inPageTemplate))return inPageTemplate;
        }
        return FindInPageTemplateFolder(fallbackKey, templateUxmlPath);
    }

    /* search if the there is templpate(uxml file) in parentUxmlPath+pageTemplate   
        that have the name candidateName of the visual element in our naming pattern
     */
    private static string FindInPageTemplateFolder(string candidateName, string parentUxmlPath){
        string parentDir = Path.GetDirectoryName(parentUxmlPath) ?? "Assets";
        string pageTemplateDir = Path.Combine(parentDir, "pageTemplate").Replace('\\', '/');

        if (!Directory.Exists(pageTemplateDir))return null;

        string cleanName = Path.GetFileNameWithoutExtension(candidateName);
        string[] candidates ={
            $"{cleanName}.uxml",
            cleanName.StartsWith("Section", StringComparison.OrdinalIgnoreCase)
                ? $"{cleanName.Substring("Section".Length)}Page.uxml"
                : $"Section{cleanName}.uxml"
        };
        foreach (string candidateFile in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string fullPath = Path.Combine(pageTemplateDir, candidateFile).Replace('\\', '/');
            if (File.Exists(fullPath))
                return fullPath;
        }
        return null;
    }


    /* create an array to traduct type of visual element into type of c# code ( needed for the input of specifique inout methode)
    and maybe to persist more efficiently than serialisation */
    private static void BuildVisualElementTypeCache()
    {
        if (visualElementTypesByName != null) return;
        visualElementTypesByName = new Dictionary<string, Type>(StringComparer.Ordinal);
        TypeCache.TypeCollection allTypes = TypeCache.GetTypesDerivedFrom<VisualElement>();

        foreach (Type type in allTypes){
            if (type.IsAbstract) continue;
            if (!visualElementTypesByName.ContainsKey(type.Name) || type.Namespace == "UnityEngine.UIElements"){
                visualElementTypesByName[type.Name] = type;
            }
        }
        visualElementTypesByName[nameof(VisualElement)] = typeof(VisualElement);
    }

    private static Type ResolveElementType(XElement element){
        if (element == null || element.Name == null)
            return typeof(VisualElement);
        
        if (!(visualElementTypesByName.Count > 0)) BuildVisualElementTypeCache();

        string localName = element.Name.LocalName;

        if (string.IsNullOrWhiteSpace(localName))
        return typeof(VisualElement);

    return visualElementTypesByName.TryGetValue(localName, out Type resolvedType) && resolvedType != null
        ? resolvedType
        : typeof(VisualElement);
    }
    
/*===================================================================================================
                            version managment func  
*/

    /* replace all of the generated part of the code 
    and only add!! specifique empty function of input if they are not already declared */
    private string MergeDevHandlersAndGeneratedCode(
    string existingDevBlock,
    IEnumerable<(string ElementName, Type ResolvedType)> currentInputElements){
        var inputs = currentInputElements.ToList();
        var activeMethodNames = new HashSet<string>(StringComparer.Ordinal);
        var expectedMethods = new List<(string MethodName, string Signature, string ValueTypeName)>();

        foreach (var item in inputs){
            string pascalName = ToPascalCase(item.ElementName);
            string methodName = $"On{pascalName}Changed";
            string valueTypeName = FormatCSharpType(GetInputValueType(item.ResolvedType));

            activeMethodNames.Add(methodName);
            expectedMethods.Add((methodName, $"private void {methodName}({valueTypeName} value)", valueTypeName));
        }

        var sb = new StringBuilder();
        var alreadyPresent = new HashSet<string>(StringComparer.Ordinal);

        if (!string.IsNullOrWhiteSpace(existingDevBlock)){
            /* Détecte les méthodes On...Changed déjà présentes  est suis les cas suivant 
            nomMethode V = est présent | nomMethode= X est pas présent 
            nomMethode V + inputField X = // [deprecated]
            nomMethode X + inputField X =  error (le script dépend de l'inpput field)
            nomMethode X + inputField V = creer la fonction 
            nomMethode V + inputField V = rien ou redéclare avec la bonne déclaration  
            */
            var lines = existingDevBlock.Replace("\r\n", "\n").Split('\n');
            var methodRegex = new System.Text.RegularExpressions.Regex(@"\b(On[A-Za-z0-9_]+Changed)\s*\(");
            bool nextMethodDeprecated = false;

            foreach (var rawLine in lines){
                string line = rawLine;
                var match = methodRegex.Match(line);

                if (match.Success && line.Contains("private void")){
                    string existingMethodName = match.Groups[1].Value;
                    alreadyPresent.Add(existingMethodName);

                    if (!activeMethodNames.Contains(existingMethodName) && !nextMethodDeprecated){
                        sb.AppendLine("    // [DEPRECATED] Input absent du UXML");
                        nextMethodDeprecated = true;
                    }
                }
                else if (line.TrimStart().StartsWith("// [DEPRECATED]")){
                    nextMethodDeprecated = true;
                }
                else if (!string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith("//")){
                    nextMethodDeprecated = false;
                }
                sb.AppendLine(line.TrimEnd('\r'));
            }
        }
        // Ajoute les nouvelles méthodes / redéclare ou marque dépracated selon les cas précédent 
        foreach (var expected in expectedMethods){
            if (alreadyPresent.Contains(expected.MethodName))continue;
            if (sb.Length > 0 && !sb.ToString().EndsWith("\n\n"))sb.AppendLine();
            sb.AppendLine($"    {expected.Signature}");
            sb.AppendLine("    {");
            sb.AppendLine("    }");
        }
        return sb.ToString().TrimEnd('\r', '\n');
    }
/*===================================================================================================
                            build output file function 
*/


    private static string buildGeneratedView(
    string originalUxmlPath,
    string className,
    string controllerTypeName,
    IEnumerable<(string ElementName, Type ResolvedType)> elements)
{
    var elemList = elements.ToList();
    var inputList = elemList.Where(e => IsInputVisualElement(e.ResolvedType)).ToList();

    var propertiesSb = new StringBuilder();
    var bindQueriesSb = new StringBuilder();
    var bindInputsSb = new StringBuilder();
    var bindInputEventsSb = new StringBuilder();

    foreach (var item in elemList)
    {
        string propName = ToPascalCase(item.ElementName);
        string typeName = FormatTypeName(item.ResolvedType);

        propertiesSb.Append($@"    public {typeName} {propName} {{ get; private set; }}
");
        bindQueriesSb.Append($@"        {propName} = root.Q<{typeName}>(""{item.ElementName}"");
");
    }

    foreach (var inp in inputList)
    {
        string propName = ToPascalCase(inp.ElementName);
        Type valueType = GetInputValueType(inp.ResolvedType) ?? typeof(object);
        string valueTypeName = FormatTypeName(valueType);
        string genericHandlerName = GetGenericInputHandlerName(valueTypeName);

        bindInputsSb.Append($@"        if ({propName} != null) InputFieldsByName[""{inp.ElementName}""] = {propName};
");

        bindInputEventsSb.Append($@"        {propName}?.RegisterValueChangedCallback(evt =>
        {{
            _controller.{genericHandlerName}(""{inp.ElementName}"", evt.newValue);
            _controller.On{propName}Changed(evt.newValue);
        }});
");
    }

    string template = $@"// <auto-generated>
// Généré depuis : {originalUxmlPath}
// </auto-generated>
using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

public partial class {className}
{{
    private {controllerTypeName} _controller;

{propertiesSb}    public Dictionary<string, VisualElement> InputFieldsByName {{ get; }} = new Dictionary<string, VisualElement>(StringComparer.Ordinal);

    public void SetController({controllerTypeName} controller)
    {{
        _controller = controller;
    }}

    public void Bind(VisualElement root)
    {{
        if (root == null) return;
        InputFieldsByName.Clear();

{bindQueriesSb}{bindInputsSb}    }}

    public void BindInputEvents()
    {{
        if (_controller == null) return;

{bindInputEventsSb}    }}
}}
";

    return template;
}

private static string GetGenericInputHandlerName(string valueTypeName)
{
    return valueTypeName switch
    {
        "float" or "Single" => "OnFloatInputChanged",
        "bool" or "Boolean" => "OnBoolInputChanged",
        "int" or "Int32" => "OnIntInputChanged",
        "string" or "String" => "OnStringInputChanged",
        _ => "OnValueInputChanged"
    };
}
    private static string FormatTypeName(Type type){
        if (type == null || !typeof(VisualElement).IsAssignableFrom(type)) return "VisualElement";

        if (type.Namespace == "UnityEngine.UIElements") return type.Name;

        return string.IsNullOrEmpty(type.Namespace) ? type.Name : $"{type.Namespace}.{type.Name}";
    }

    private static string ToPascalCase(string raw){
        string[] parts = raw.Split(new[] { '-', '_', ' ', '.', '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "Element";

        var sb = new StringBuilder();
        foreach (string part in parts){
            string clean = new string(part.Where(char.IsLetterOrDigit).ToArray());
            if (clean.Length == 0) continue;

            if (char.IsDigit(clean[0])) sb.Append('_');

            sb.Append(char.ToUpperInvariant(clean[0]));
            if (clean.Length > 1) sb.Append(clean.Substring(1));
        }
        return sb.Length > 0 ? sb.ToString() : "Element";
    }

/*========================================================================
 basicly generate the controller 
========================================================================*/
// --- DEBUT SECTION 3 : Helpers InputField & Section ---
        private static string ExtractSectionName(string rawFileName){
            string pascal = ToPascalCase(rawFileName);
            if (pascal.StartsWith("Section", StringComparison.OrdinalIgnoreCase) && pascal.Length > "Section".Length)
                pascal = pascal.Substring("Section".Length);
            if (pascal.EndsWith("View", StringComparison.OrdinalIgnoreCase) && pascal.Length > "View".Length)
                pascal = pascal.Substring(0, pascal.Length - "View".Length);
            return pascal;
        }
        private static bool IsInputVisualElement(Type type){
            if (type == null || !typeof(VisualElement).IsAssignableFrom(type)) return false;

            Type current = type;
            while (current != null && current != typeof(object)){
                if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(BaseField<>))
                    return true;

                current = current.BaseType;
            }
            return false;
        }

        private static Type GetInputValueType(Type inputType){
            Type current = inputType;
            while (current != null && current != typeof(object)){
                if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(BaseField<>))
                    return current.GetGenericArguments()[0];
                current = current.BaseType;
            }
            return typeof(object);
        }

        private static string FormatCSharpType(Type type){
            if (type == typeof(bool)) return "bool";
            if (type == typeof(int)) return "int";
            if (type == typeof(float)) return "float";
            if (type == typeof(double)) return "double";
            if (type == typeof(string)) return "string";

            if (type.IsGenericType){
                string genericName = type.Name.Split('`')[0];
                string args = string.Join(", ", type.GetGenericArguments().Select(FormatCSharpType));
                string nsPrefix = string.IsNullOrEmpty(type.Namespace) ? string.Empty : $"{type.Namespace}.";
                return $"{nsPrefix}{genericName}<{args}>";
            }

            if (type.Namespace == "UnityEngine.UIElements") return type.Name;

            return string.IsNullOrEmpty(type.Namespace) ? type.Name : $"{type.Namespace}.{type.Name}";
        }
        // --- FIN SECTION 3 ---
    /*
    vas récupérer le fichier de code générer si il existe et récupére la partie dev
    si ça n'existe pas ressort string vide ""
    */
    private string GetExistingDevBlock(string className, MvcType mvcType)
    {
        if (string.IsNullOrWhiteSpace(className) || string.IsNullOrWhiteSpace(rootDirFullPath))
            return "";

        string fileName = className+mvcType.ToString().ToLower()+"Generated.cs";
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

        const string startMarker = "// --- DEV START ---";
        const string endMarker = "// --- DEV END ---";

        int startIndex = content.IndexOf(startMarker, StringComparison.Ordinal);
        if (startIndex < 0)
            return "";

        startIndex += startMarker.Length;
        int endIndex = content.IndexOf(endMarker, startIndex, StringComparison.Ordinal);
        if (endIndex < 0)
            return "";

        return content.Substring(startIndex, endIndex - startIndex);
    }
        
    //existingDevBlock
    private string BuildControllerClass(
    string originalUxmlPath,
    string className,
    IEnumerable<(string ElementName, Type ResolvedType)> elements){
    var inputElements = elements
        .Where(e => IsInputVisualElement(e.ResolvedType))
        .ToList();

    var fieldNamesSb = new StringBuilder();
    var handlerEntriesSb = new StringBuilder();

    foreach (var item in inputElements){
        string pascalName = ToPascalCase(item.ElementName);
        string valueTypeName = FormatCSharpType(GetInputValueType(item.ResolvedType));

        fieldNamesSb.AppendLine($"        \"{item.ElementName}\",");
        handlerEntriesSb.AppendLine($"            [\"{item.ElementName}\"] = value => On{pascalName}Changed(({valueTypeName})value),");
    }

    string mergedHandlers = MergeDevHandlersAndGeneratedCode(GetExistingDevBlock(className,MvcType.Controller), inputElements);

    string template = $@"// <auto-generated>
        // Généré depuis : {originalUxmlPath}
        // </auto-generated>
        using System;
        using System.Collections.Generic;
        using UnityEngine.UIElements;

        public partial class {className}
        {{
            public static readonly HashSet<string> InputFieldNames = new HashSet<string>(StringComparer.Ordinal)
            {{
        __FIELD_NAMES__    }};

            public Dictionary<string, Action<object>> CreateInputFieldHandlers()
            {{
                return new Dictionary<string, Action<object>>(StringComparer.Ordinal)
                {{
        __HANDLER_ENTRIES__        }};
            }}

            // <dev-handlers:start>
        __DEV_HANDLERS__
            // <dev-handlers:end>
        }}
        ";

            return template
                .Replace("__FIELD_NAMES__", fieldNamesSb.ToString())
                .Replace("__HANDLER_ENTRIES__", handlerEntriesSb.ToString())
                .Replace("__DEV_HANDLERS__", mergedHandlers);
    }
    // --- FIN SECTION 4 ---   
/*========================================================================
 basicly generate the data class
========================================================================*/
}
#endif