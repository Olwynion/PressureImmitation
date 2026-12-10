using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class TestSceneLightingDependencies
{
    [TestCase("Assets/Scenes/3D Scene/Lightmap-0_comp_light.exr")]
    [TestCase("Assets/Scenes/3D Scene/Lightmap-0_comp_dir.png")]
    [TestCase("Assets/Scenes/3D Scene/Lightmap-0_comp_shadowmask.png")]
    public void StandScene_PreservesBakedLightingTexture(string path)
    {
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(path), path);
        var dependencies = AssetDatabase.GetDependencies("Assets/Scenes/3D Scene.unity", true);
        CollectionAssert.Contains(dependencies, path);
    }
}
