using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

/// <summary>
/// Unity no longer imports .js files as text (UnityScript is gone), so
/// Resources.Load&lt;TextAsset&gt; could not read them. This importer turns
/// every .js file in the project into a TextAsset.
///
/// It is needed for Resources/Teacher/cloud-config.js: the teacher
/// dashboard loads it with a script tag, and the game (CloudSync) reads the
/// same file as text. So the Supabase URL and key live in ONE place.
/// </summary>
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
