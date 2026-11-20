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

public static class UxmlBindingGenerator
{
    private static Dictionary<string, Type> _visualElementTypesByName;

    private sealed class TemplateRefInfo
    {
        public string PropertyName;
        public string TemplateKey;
        public string ResolvedUxmlPath;
    }

    [MenuItem("Tools/UI Toolkit/Generate Bindings From Selected UXML")]
    public static void GenerateFromSelectedUxml()
    {
        UnityEngine.Object selected = Selection.activeObject;
        if (selected == null)
        {
            Debug.LogWarning("[UxmlBindingGenerator] Sélectionne un fichier .uxml dans la fenêtre Project.");
            return;
        }

        string assetPath = AssetDatabase.GetAssetPath(selected);
        if (string.IsNullOrEmpty(assetPath) || !assetPath.EndsWith(".uxml", StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogWarning("[UxmlBindingGenerator] L'élément sélectionné n'est pas un fichier .uxml.");
            return;
        }

        BuildVisualElementTypeCache();

        XDocument doc = XDocument.Load(assetPath);
        if (doc.Root == null) return;

        // 1. Balises <Template> (et <Instance>)
        List<TemplateRefInfo> templateRefs = ExtractTemplateReferences(doc, assetPath);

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

        // 3. Pour tout élément commençant par "Section", tenter de trouver un template dans pageTemplate/
        List<TemplateRefInfo> sectionTemplates = ResolveSectionTemplates(
            namedElements.Select(e => e.ElementName),
            assetPath,
            templateRefs
        );

        List<TemplateRefInfo> allTemplates = templateRefs
            .Concat(sectionTemplates)
            .GroupBy(t => t.PropertyName)
            .Select(g => g.First())
            .ToList();

        string baseFileName = Path.GetFileNameWithoutExtension(assetPath);
        string className = ToPascalCase(baseFileName) + "View";
        string outputDir = Path.GetDirectoryName(assetPath) ?? "Assets";
        string outputPath = Path.Combine(outputDir, $"{className}.Generated.cs");

        string code = BuildCSharpSource(assetPath, className, namedElements, allTemplates);
        File.WriteAllText(outputPath, code, Encoding.UTF8);

        AssetDatabase.Refresh();
        Debug.Log($"[UxmlBindingGenerator] Généré : {outputPath} ({namedElements.Count} éléments, {allTemplates.Count} templates)");
    }

    private static List<TemplateRefInfo> ExtractTemplateReferences(XDocument doc, string parentUxmlPath)
    {
        var results = new List<TemplateRefInfo>();

        foreach (XElement el in doc.Descendants())
        {
            string local = el.Name.LocalName;
            if (local != "Template" && local != "Instance") continue;

            string nameAttr = el.Attribute("name")?.Value?.Trim();
            string srcAttr = el.Attribute("src")?.Value?.Trim();
            string templateAttr = el.Attribute("template")?.Value?.Trim();

            string key = !string.IsNullOrEmpty(nameAttr)
                ? nameAttr
                : (!string.IsNullOrEmpty(templateAttr) ? templateAttr : srcAttr);

            if (string.IsNullOrEmpty(key)) continue;

            string resolvedPath = ResolveTemplateUxmlPath(srcAttr, key, parentUxmlPath);
            string propName = ToPascalCase(Path.GetFileNameWithoutExtension(resolvedPath ?? key)) + "Template";

            results.Add(new TemplateRefInfo
            {
                PropertyName = propName,
                TemplateKey = key,
                ResolvedUxmlPath = resolvedPath
            });
        }

        return results;
    }

    private static List<TemplateRefInfo> ResolveSectionTemplates(
        IEnumerable<string> elementNames,
        string parentUxmlPath,
        List<TemplateRefInfo> existingTemplates)
    {
        var results = new List<TemplateRefInfo>();

        foreach (string elementName in elementNames)
        {
            if (!elementName.StartsWith("Section", StringComparison.OrdinalIgnoreCase))
                continue;

            bool alreadyCovered = existingTemplates.Any(t =>
                string.Equals(t.TemplateKey, elementName, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(t.ResolvedUxmlPath) &&
                 string.Equals(Path.GetFileNameWithoutExtension(t.ResolvedUxmlPath), elementName, StringComparison.OrdinalIgnoreCase)));

            if (alreadyCovered) continue;

            string foundPath = FindInPageTemplateFolder(elementName, parentUxmlPath);
            results.Add(new TemplateRefInfo
            {
                PropertyName = ToPascalCase(elementName) + "Template",
                TemplateKey = elementName,
                ResolvedUxmlPath = foundPath
            });
        }

        return results;
    }

    private static string ResolveTemplateUxmlPath(string srcAttr, string fallbackKey, string parentUxmlPath)
    {
        if (!string.IsNullOrEmpty(srcAttr))
        {
            string cleanSrc = srcAttr.Replace('\\', '/');
            if (File.Exists(cleanSrc))
                return cleanSrc;

            string parentDir = Path.GetDirectoryName(parentUxmlPath) ?? "Assets";
            string relativeCandidate = Path.Combine(parentDir, cleanSrc).Replace('\\', '/');
            if (File.Exists(relativeCandidate))
                return relativeCandidate;

            string fileNameOnly = Path.GetFileNameWithoutExtension(cleanSrc);
            string inPageTemplate = FindInPageTemplateFolder(fileNameOnly, parentUxmlPath);
            if (!string.IsNullOrEmpty(inPageTemplate))
                return inPageTemplate;
        }

        return FindInPageTemplateFolder(fallbackKey, parentUxmlPath);
    }

    private static string FindInPageTemplateFolder(string candidateName, string parentUxmlPath)
    {
        string parentDir = Path.GetDirectoryName(parentUxmlPath) ?? "Assets";
        string pageTemplateDir = Path.Combine(parentDir, "pageTemplate").Replace('\\', '/');

        if (!Directory.Exists(pageTemplateDir))
            return null;

        string cleanName = Path.GetFileNameWithoutExtension(candidateName);
        string[] candidates =
        {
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

    private static void BuildVisualElementTypeCache()
    {
        if (_visualElementTypesByName != null) return;

        _visualElementTypesByName = new Dictionary<string, Type>(StringComparer.Ordinal);
        TypeCache.TypeCollection allTypes = TypeCache.GetTypesDerivedFrom<VisualElement>();

        foreach (Type type in allTypes)
        {
            if (type.IsAbstract) continue;

            if (!_visualElementTypesByName.ContainsKey(type.Name) || type.Namespace == "UnityEngine.UIElements")
            {
                _visualElementTypesByName[type.Name] = type;
            }
        }

        _visualElementTypesByName[nameof(VisualElement)] = typeof(VisualElement);
    }

    private static Type ResolveElementType(XElement element)
    {
        string localName = element.Name.LocalName;

        if (localName.Contains('.'))
        {
            Type directType = Type.GetType(localName);
            if (directType != null && typeof(VisualElement).IsAssignableFrom(directType))
                return directType;

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type found = asm.GetType(localName);
                if (found != null && typeof(VisualElement).IsAssignableFrom(found))
                    return found;
            }
        }

        if (_visualElementTypesByName.TryGetValue(localName, out Type cachedType))
            return cachedType;

        return typeof(VisualElement);
    }

    private static string BuildCSharpSource(
        string sourceAssetPath,
        string className,
        IEnumerable<(string ElementName, Type ResolvedType)> elements,
        IEnumerable<TemplateRefInfo> templates)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated>");
        sb.AppendLine($"// Généré depuis : {sourceAssetPath}");
        sb.AppendLine("// </auto-generated>");
        sb.AppendLine("using UnityEditor;");
        sb.AppendLine("using UnityEngine.UIElements;");
        sb.AppendLine();
        sb.AppendLine($"public partial class {className}");
        sb.AppendLine("{");

        var elemList = elements.ToList();
        var tplList = templates.ToList();

        foreach (var item in elemList)
        {
            string propName = ToPascalCase(item.ElementName);
            string typeName = FormatTypeName(item.ResolvedType);
            sb.AppendLine($"    public {typeName} {propName} {{ get; private set; }}");
        }

        foreach (var tpl in tplList)
        {
            sb.AppendLine($"    public VisualTreeAsset {tpl.PropertyName} {{ get; private set; }}");
        }

        sb.AppendLine();
        sb.AppendLine("    public void Bind(VisualElement root)");
        sb.AppendLine("    {");
        sb.AppendLine("        if (root == null) return;");
        sb.AppendLine();

        foreach (var item in elemList)
        {
            string propName = ToPascalCase(item.ElementName);
            string typeName = FormatTypeName(item.ResolvedType);
            sb.AppendLine($"        {propName} = root.Q<{typeName}>(\"{item.ElementName}\");");
        }

        foreach (var tpl in tplList)
        {
            if (!string.IsNullOrEmpty(tpl.ResolvedUxmlPath))
            {
                sb.AppendLine($"        {tpl.PropertyName} = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(\"{tpl.ResolvedUxmlPath}\");");
            }
            else
            {
                sb.AppendLine($"        // Template non résolu automatiquement pour : {tpl.TemplateKey}");
            }
        }

        sb.AppendLine("    }");
        sb.AppendLine("}");

        return sb.ToString();
    }

    private static string FormatTypeName(Type type)
    {
        if (type == null || !typeof(VisualElement).IsAssignableFrom(type))
            return "VisualElement";

        if (type.Namespace == "UnityEngine.UIElements")
            return type.Name;

        return string.IsNullOrEmpty(type.Namespace) ? type.Name : $"{type.Namespace}.{type.Name}";
    }

    private static string ToPascalCase(string raw)
    {
        string[] parts = raw.Split(new[] { '-', '_', ' ', '.', '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "Element";

        var sb = new StringBuilder();
        foreach (string part in parts)
        {
            string clean = new string(part.Where(char.IsLetterOrDigit).ToArray());
            if (clean.Length == 0) continue;

            if (char.IsDigit(clean[0]))
                sb.Append('_');

            sb.Append(char.ToUpperInvariant(clean[0]));
            if (clean.Length > 1)
                sb.Append(clean.Substring(1));
        }

        return sb.Length > 0 ? sb.ToString() : "Element";
    }
}
#endif