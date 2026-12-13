using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

// Imports .js as TextAsset (cloud-config.js shared by dashboard + CloudSync)
[ScriptedImporter(1, "js")]
public class JsTextImporter : ScriptedImporter
{
    public override void OnImportAsset(AssetImportContext ctx)
    {
        TextAsset text = new TextAsset(File.ReadAllText(ctx.assetPath));
        ctx.AddObjectToAsset("text", text);
        ctx.SetMainObject(text);
    }
}
