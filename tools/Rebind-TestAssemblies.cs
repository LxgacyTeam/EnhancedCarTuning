using System;
using System.IO;
using System.Collections.Generic;
using Mono.Cecil;

// Test-only copies use non-reserved Unity assembly names. Production DLLs are
// untouched. This lets the editor serialize native components from game DLLs.
public static class RebindTestAssemblies
{
    private static string Name(string name) { return name=="Assembly-CSharp"?"ECT.TestGame":name=="Assembly-CSharp-firstpass"?"ECT.TestGameFirstpass":name; }
    private static void ResolvePatchAttributes(TypeDefinition type)
    {
        foreach(var attribute in type.CustomAttributes)
            if(attribute.AttributeType.FullName=="HarmonyLib.HarmonyPatch")
            {var count=attribute.ConstructorArguments.Count;count+=attribute.Fields.Count+attribute.Properties.Count;}
        foreach(var nested in type.NestedTypes)ResolvePatchAttributes(nested);
    }
    public static int Main(string[] args)
    {
        try { Rebind(args);return 0; }
        catch(Exception e) { Console.Error.WriteLine(e);return 1; }
    }
    private static void Rebind(string[] args)
    {
        var resolver=new DefaultAssemblyResolver();resolver.AddSearchDirectory(args[0]);resolver.AddSearchDirectory(args[1]);
        var changedFiles=new List<string>();
        foreach(string path in Directory.GetFiles(args[0],"*.dll"))
        {
            using(var input=new MemoryStream(File.ReadAllBytes(path)))
            using(var assembly=AssemblyDefinition.ReadAssembly(input,new ReaderParameters { AssemblyResolver=resolver }))
            {
                // Re-encode typeof(GameType) arguments with the renamed scope;
                // otherwise Cecil preserves their old assembly-qualified blobs.
                if(assembly.Name.Name=="EnhancedCarTuning")foreach(var type in assembly.MainModule.Types)ResolvePatchAttributes(type);
                bool changed=false;string name=Name(assembly.Name.Name);
                if(name!=assembly.Name.Name){assembly.Name.Name=name;changed=true;}
                foreach(var reference in assembly.MainModule.AssemblyReferences)
                {name=Name(reference.Name);if(name!=reference.Name){reference.Name=name;changed=true;}}
                if(!changed)continue;
                string temp=path+".tmp";assembly.Write(temp);changedFiles.Add(path);
            }
        }
        resolver.Dispose();
        foreach(string path in changedFiles){File.Copy(path+".tmp",path,true);File.Delete(path+".tmp");}
    }
}
