using System;
using System.IO;
using UnityEditor;
using UnityEngine;
static class PathHelpers
{
    public static string GetFullPath(string pathFromRootProjectDir)
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, pathFromRootProjectDir.TrimStart('/', '\\'));
    }
    
    public static string GetPathFromRootDirProject(string fullPath)
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.GetRelativePath(projectRoot, fullPath!=null?fullPath:"");
    }

    public static string GetSelectedUxmlFullPath()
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

}