using System.IO;
using UnityEditor;
using UnityEngine;

public static class ShipArtAudit
{
    public static void Inspect()
    {
        foreach(string path in Directory.GetFiles("Assets/Resources/Ships","*.png"))
        {
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path.Replace('\\','/'));
            var importer=(TextureImporter)AssetImporter.GetAtPath(path.Replace('\\','/'));
            Debug.Log("SHIP ART AUDIT "+path+" imported="+texture.width+"x"+texture.height+" npot="+importer.npotScale);
        }
    }
}
