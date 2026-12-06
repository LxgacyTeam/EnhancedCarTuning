using System;
using System.IO;
using UnityEngine;
using UnityEditor;

public static class BuildPlateAssets
{
    public static void BuildWindows() { Build(BuildTarget.StandaloneWindows64,"Windows"); }
    public static void BuildLinux() { Build(BuildTarget.StandaloneLinux64,"Linux"); }
    private static void Build(BuildTarget target,string platform)
    {
        const string shader="Assets/PlateOpaque.shader";
        var source=AssetDatabase.LoadAssetAtPath<Shader>(shader);
        if(!source || ShaderUtil.ShaderHasError(source))throw new Exception("Plate shader failed to compile.");
        var destination=Path.GetFullPath(Path.Combine(Application.dataPath,"../../src/EnhancedCarTuning.Resources/assets/"+platform));Directory.CreateDirectory(destination);
        var staging=Path.GetFullPath(Path.Combine(Application.dataPath,"../Temp/PlateAssets/"+platform));Directory.CreateDirectory(staging);
        var result=BuildPipeline.BuildAssetBundles(staging,new[]{new AssetBundleBuild { assetBundleName="ect-plates.bundle",assetNames=new[]{shader},addressableNames=new[]{"plate-opaque"} }},BuildAssetBundleOptions.ChunkBasedCompression,target);
        if(!result)throw new Exception("Plate asset bundle failed.");
        foreach(var name in new[]{"ect-plates.bundle","ect-plates.bundle.manifest"})File.Copy(Path.Combine(staging,name),Path.Combine(destination,name),true);
        Debug.Log("ECT_PLATES_OK platform="+platform);
    }
}
