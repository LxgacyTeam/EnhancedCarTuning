using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml;
using System.Reflection;
using System.Text.RegularExpressions;
using EnhancedCarTuning;
using EnhancedCarTuning.Appearance.Plates;
using EnhancedCarTuning.Appearance.UI;
using EnhancedCarTuning.Resources;
using EnhancedCarTuning.Core;
using HarmonyLib;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class PlateVerification
{
    private static readonly List<string> checks=new List<string>();
    private static string output;
    private static void Check(bool success,string label) { if(!success)throw new Exception("FAILED: "+label);checks.Add(label);Debug.Log("PASS: "+label); }
    public static void Run()
    {
        output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../verification"));Directory.CreateDirectory(output);
        AccessTools.Method(typeof(BepInEx.Paths),"SetExecutablePath").Invoke(null,new object[]{Path.Combine(output,"TestGame.exe"),Path.Combine(output,"BepInEx"),null,null});
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        File.Delete(Path.Combine(output,"failure.txt"));
        File.Delete(PlateDefaults.ConfigPath);PlateDefaults.Clear();
        try { Verify();File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);Debug.Log("ECT_PLATE_TESTS_OK checks="+checks.Count); }
        catch(Exception e) { File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());throw; }
    }
    private static void Verify()
    {
        var catalog=PlateDefaults.Parse(System.Text.Encoding.UTF8.GetString(ResourceContainer.Read("plate-defaults.json")));
        Check(catalog.cars.Count==68,"Embedded defaults contain all 68 source models");
        Check(catalog.cars.Sum(c=>c.mounts.Length)==117,"All 117 exported mounting poses are embedded");
        Check(catalog.cars.All(c=>c.front.Valid&&c.rear.Valid),"Model calibration values are valid");
        var presetCar=new GameObject("Preset catalog verification").AddComponent<CarControl>();
        Check(catalog.cars.All(c=>{presetCar.prefabName=c.id;return Newtonsoft.Json.JsonConvert.SerializeObject(PlateDefaults.For(presetCar))==Newtonsoft.Json.JsonConvert.SerializeObject(c);}),"All 68 imported default presets resolve at runtime with their exact calibration, format, visibility and detail bindings");
        UnityEngine.Object.DestroyImmediate(presetCar.gameObject);
        var bad=catalog.cars[0].Clone();bad.front.offset[0]=float.NaN;
        bool rejected=false;try { PlateDefaults.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(new PlateDefaultsFile { cars=new List<PlateModel>{bad} })); }catch { rejected=true; }
        Check(rejected,"Non-finite model positions are rejected");
        Check(PlateFlags.Region("_0ru")=="RU"&&PlateFlags.Region("_by")=="BY"&&PlateFlags.Region("__noflag")=="","Sorting prefixes are removed and noflag clears region");
        Check(PlateFlags.All.Count>250&&PlateFlags.All[0].Id=="__noflag","Flags are discovered dynamically with noflag first");
        Check(!PlateFlags.ValidId("../ru")&&!PlateFlags.ValidId("ru.png"),"Saved flag IDs cannot escape the flag folder");
        var settings=new PlateSettings();settings.Front.Text="B456CD99";settings.Rear.Text="A123BC77";settings.Rear.Shape=1;settings.Rear.Font=1;settings.Rear.Flag="__noflag";settings.Front.Frame=Color.red;
        var doc=new XmlDocument();doc.LoadXml("<Car/>");PlateXml.Write(doc.DocumentElement,settings);
        bool xmlRead=PlateXml.TryRead(doc.OuterXml,out var copy);
        File.WriteAllText(Path.Combine(output,"xml-roundtrip.txt"),doc.OuterXml+"\nread="+xmlRead+"\nfront="+copy.Front.Equals(settings.Front)+" rear="+copy.Rear.Equals(settings.Rear)+"\n"+Newtonsoft.Json.JsonConvert.SerializeObject(copy,new Newtonsoft.Json.JsonSerializerSettings { ContractResolver=new AllFields() }));
        Check(xmlRead&&copy.Equals(settings),"Front/rear text, flags, fonts, shape, visibility and colors round-trip through vehicle XML");
        Check(!doc.OuterXml.Contains("position")&&!doc.OuterXml.Contains("offset")&&!doc.OuterXml.Contains("parent"),"Player/network XML contains no mounting transforms or parent paths");
        var duplicate=new XmlDocument();duplicate.LoadXml(doc.OuterXml);duplicate.DocumentElement.AppendChild(duplicate.DocumentElement.FirstChild.CloneNode(true));
        Check(!PlateXml.TryRead(duplicate.OuterXml,out _),"Duplicate plate payload is rejected");
        Check(!PlateXml.TryRead(doc.OuterXml.Replace("font=\"0\"","font=\"9\""),out _),"Invalid font index is rejected");
        Check(PlateXml.TryRead("<Car/>",out var stock)&&stock.Equals(new PlateSettings()),"Legacy saves without plate XML load default appearance");
        var cloned=settings.Clone();cloned.Front.Text="X";Check(settings.Front.Text=="B456CD99","Preview copies cannot mutate the committed appearance");
        Check(EmbeddedAssets.RasterFontNames.Any(n=>n.IndexOf("pribambas",StringComparison.OrdinalIgnoreCase)>=0)&&EmbeddedAssets.RasterFontNames.Any(n=>n.IndexOf("road",StringComparison.OrdinalIgnoreCase)>=0),"Both supplied plate fonts are registered");
        var longLook=new PlateLook { Text="A123BC77" };var png=PlateRaster.Render(longLook,0);File.WriteAllBytes(Path.Combine(output,"plate-face-long.png"),png);
        var squareLook=longLook.Clone();squareLook.Font=1;squareLook.Shape=1;File.WriteAllBytes(Path.Combine(output,"plate-face-square.png"),PlateRaster.Render(squareLook,1));
        var noFlag=longLook.Clone();noFlag.Flag="__noflag";File.WriteAllBytes(Path.Combine(output,"plate-face-noflag.png"),PlateRaster.Render(noFlag,0));
        var face=new Texture2D(2,2);face.LoadImage(png);Check(face.width==1024&&face.height==216,"Long plate raster has the correct aspect ratio");
        var pixels=face.GetPixels32();Check(pixels.All(p=>p.a==255),"The plate face is fully opaque");
        bool red=false,blue=false;for(int y=15;y<70;y++)for(int x=20;x<120;x++){var c=face.GetPixel(x,y);red|=c.r>.6f&&c.g<.3f;blue|=c.b>.4f&&c.r<.3f;}
        Check(red&&blue,"Russian flag is visible in the lower-left corner");UnityEngine.Object.DestroyImmediate(face);
        var carObject=new GameObject("Plate test car");var car=carObject.AddComponent<CarControl>();car.prefabName="QA_CAR";car.tr_view=carObject.transform;car.view_LOD1=carObject.transform;car.bounds=new Bounds(Vector3.zero,new Vector3(2,1,4));
        var plateState=PlateState.Ensure(car);var model=new PlateModel { id="QA_CAR",front=new PlateCalibration(),rear=new PlateCalibration { enabled=false },mounts=new[]{new PlateMount { side="front",parentPath="",sourcePath="test",position=new float[3],rotation=new[]{0f,0f,0f,1f},scale=new[]{1f,1f,1f},carPosition=new float[3],carRotation=new[]{0f,0f,0f,1f},carScale=new[]{1f,1f,1f} }} };
        plateState.SetModel(model);plateState.Preview(new PlateSettings());AccessTools.Method(typeof(PlateState),"LateUpdate").Invoke(plateState,null);
        var plates=car.GetComponentsInChildren<PlateDisplay>(true);Check(plates.Length==2&&plates.Count(p=>p.GetComponent<MeshRenderer>().enabled)==1,"Model defaults independently control front and rear visibility");
        Check(plates[0].GetComponent<MeshRenderer>().sharedMaterial.mainTexture==plates[1].GetComponent<MeshRenderer>().sharedMaterial.mainTexture,"Identical front and rear faces share one cached texture");
        Check(plates.All(p=>p.GetComponentsInChildren<TextMesh>(true).Length==0),"No overlay TextMesh remains on the vehicle");
        var front=plates.Single(p=>p.Mount.side=="front");var renderer=front.GetComponent<MeshRenderer>();
        Check(renderer.sharedMaterial.shader.name=="ECT/PlateOpaque"&&renderer.sharedMaterial.renderQueue==2000,"Production plate uses the dedicated opaque geometry shader");
        var mesh=front.GetComponent<MeshFilter>().sharedMesh;
        Check(mesh.subMeshCount==2&&Math.Abs(mesh.bounds.size.x-.52f)<.0001f&&Math.Abs(mesh.bounds.size.z-.012f)<.00001f,"Plate has separate frame/face submeshes and a solid 12 mm backing");
        Check(Math.Abs(front.transform.localPosition.z-.012f)<.00001f&&Math.Abs(front.transform.localPosition.z+mesh.bounds.min.z)<.00001f,"The thicker plate projects outwards and its backing remains on the mounting surface");
        var tilted=model.Clone();tilted.front.scale=1.5f;tilted.front.angles=new[]{0f,20f,0f};tilted.front.offset=new[]{.02f,.01f,.03f};plateState.SetModel(tilted);
        front=Displays(car).Single(p=>p.Mount.side=="front");
        Check(Vector3.Distance(front.transform.TransformPoint(new Vector3(0,0,-.012f)),front.StockWorldMatrix.MultiplyPoint3x4(new Vector3(.02f,.01f,.03f)))<.00001f,"The 12 mm backing keeps its anchor when the plate is scaled and tilted in DEBUG");
        plateState.SetModel(model);front=Displays(car).Single(p=>p.Mount.side=="front");
        var camera=new GameObject("Plate camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=.18f;camera.aspect=16f/9;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.18f,.21f,.23f);camera.transform.position=new Vector3(0,0,2);camera.transform.LookAt(Vector3.zero);camera.nearClipPlane=.01f;
        var visible=Render(camera,"plate-front.png");Check(visible.Count(c=>c.r>204&&c.g>204&&c.b>204)>10000,"The plate face renders from its outward side");
        Check(visible.Where((c,i)=>i%1600<800&&c.r>150&&c.g<60&&c.b<60).Count()>10&&visible.Where((c,i)=>i%1600>=800&&c.r>150&&c.g<60&&c.b<60).Count()==0,"World-space UVs keep the flag on the viewer's left and the caption unmirrored");
        camera.transform.position=new Vector3(0,0,-2);camera.transform.LookAt(Vector3.zero);var back=Render(camera,"plate-back.png");
        Check(back.Count(c=>c.r>204&&c.g>204&&c.b>204)<30,"Text and flag do not appear through the back of the plate");
        camera.transform.position=new Vector3(0,0,2);camera.transform.LookAt(Vector3.zero);
        var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.name="Opaque car body occluder";blocker.transform.position=new Vector3(0,0,.4f);blocker.transform.localScale=new Vector3(.7f,.4f,.1f);
        var blockerMat=new Material(PlateAssets.Shader);blockerMat.color=Color.red;blocker.GetComponent<MeshRenderer>().sharedMaterial=blockerMat;
        var hidden=Render(camera,"plate-occluded.png");Check(hidden.Count(c=>c.r>204&&c.g>204&&c.b>204)==0,"Opaque car geometry fully occludes plate text, flag and background");UnityEngine.Object.DestroyImmediate(blocker);
        var bumper=new GameObject("Front_Bumper").transform;bumper.SetParent(carObject.transform,false);bumper.localPosition=new Vector3(.4f,.2f,.8f);bumper.localRotation=Quaternion.Euler(12,28,5);bumper.gameObject.AddComponent<MeshRenderer>();
        var original=front.StockWorldMatrix;var draft=plateState.Model.Clone();plateState.Reparent(draft,"front",plateState.PathOf(bumper));plateState.SetModel(draft);AccessTools.Method(typeof(PlateState),"LateUpdate").Invoke(plateState,null);
        front=car.GetComponentsInChildren<PlateDisplay>(true).Single(p=>p.Mount.side=="front");
        Check(front.transform.parent==bumper&&Vector3.Distance(original.GetColumn(3),front.StockWorldMatrix.GetColumn(3))<.0001f&&Quaternion.Angle(original.rotation,front.StockWorldMatrix.rotation)<.01f,"Changing parent detail preserves the plate world pose");
        var oldPosition=front.transform.position;bumper.localPosition+=Vector3.up*.25f;Check(Math.Abs(front.transform.position.y-oldPosition.y-.25f)<.0001f,"Plate follows the selected bumper detail");
        plateState.Commit(settings);plateState.ResetForPool();Check(plateState.Active.Equals(new PlateSettings())&&car.GetComponentsInChildren<PlateDisplay>(true).Length==0,"Pooling clears prior owner appearance and releases all plate objects");
        UnityEngine.Object.DestroyImmediate(carObject);UnityEngine.Object.DestroyImmediate(camera.gameObject);UnityEngine.Object.DestroyImmediate(blockerMat);
        var saveModel=catalog.cars[0].Clone();saveModel.front.offset[0]=.0123f;PlateDefaults.SaveModel(saveModel);
        var saved=PlateDefaults.Parse(File.ReadAllText(PlateDefaults.ConfigPath));Check(saved.cars.Count==68&&Math.Abs(saved.cars.Single(c=>c.id==saveModel.id).front.offset[0]-.0123f)<.00001f,"One export contains all models and exact edited calibration");
        PlateDefaults.SaveModel(saveModel);Check(File.Exists(PlateDefaults.ConfigPath+".bak"),"Editing defaults makes an atomic backup");
        VerifyPlateLifecycle();VerifyMoveTool();VerifyNativeUI();
    }
    private static CarControl ReadyCar(string name)
    {
        var root=new GameObject(name);var car=root.AddComponent<CarControl>();car.prefabName=name;car.tr_view=root.transform;car.view_LOD1=root.transform;car.bounds=new Bounds(Vector3.zero,new Vector3(2,1,4));return car;
    }
    private static PlateDisplay[] Displays(CarControl car)=>car.GetComponentsInChildren<PlateDisplay>(true);
    private static void VerifyPlateLifecycle()
    {
        var harmony=new Harmony("com.bigcitylegacy.ect.plate-lifecycle-verification");
        try
        {
            foreach(var type in new[]{typeof(EnhancedCarTuning.Patches.PlateCarEnabledPatch),typeof(EnhancedCarTuning.Patches.PlatePreviewReadyPatch),typeof(EnhancedCarTuning.Patches.PlateCarMeshesReadyPatch),typeof(EnhancedCarTuning.Patches.PlateDebugEscapePatch),typeof(EnhancedCarTuning.Patches.GarageCameraPatch),typeof(EnhancedCarTuning.Patches.GaragePointerPatch),typeof(EnhancedCarTuning.Patches.GarageVinylAlignPointerPatch),typeof(EnhancedCarTuning.Patches.VinylTypingPatch)})harmony.CreateClassProcessor(type).Patch();
            Check(Harmony.GetPatchInfo(AccessTools.Method(typeof(Control),"OnEnable")).Owners.Contains(harmony.Id)&&Harmony.GetPatchInfo(AccessTools.Method(typeof(EditCar_Preview),"CrateCarGO")).Owners.Contains(harmony.Id)&&Harmony.GetPatchInfo(AccessTools.Method(typeof(Control),"EventAllMeshesLoaded")).Owners.Contains(harmony.Id),"All activation, preview and mesh-ready Harmony hooks install against the real game methods");
            VerifyPlateLifecycleCore();VerifyPlatePreviewReuse();
        }
        finally { harmony.UnpatchSelf(); }
    }
    private static void VerifyPlateLifecycleCore()
    {
        var car=ReadyCar("QA_LIFECYCLE_A");var state=PlateState.Ensure(car);
        Check(Displays(car).Length==2&&Displays(car).All(p=>p.GetComponent<MeshRenderer>().enabled),"A ready car receives visible plates immediately without LateUpdate or garage controls");
        var look=new PlateSettings();look.Front.Text="FIRSTFRAME";look.Front.Frame=Color.red;look.Rear.Text="A_REAR".Replace("_","");state.Commit(look);
        Check(Displays(car).Single(p=>p.Mount.side=="front").GetComponent<MeshRenderer>().sharedMaterials[1].color==Color.red,"Loading an appearance updates the visible plate synchronously");
        AccessTools.Method(typeof(PlateState),"OnDisable").Invoke(state,null);
        Check(Displays(car).Length==0&&state.Committed.Equals(look)&&state.Active.Equals(look),"Hiding a preview releases geometry without erasing its saved appearance");
        var previewObject=new GameObject("Preview first-frame verification");var preview=previewObject.AddComponent<EditCar_Preview>();
        var camera=new GameObject("Preview camera").AddComponent<Camera>();camera.transform.position=new Vector3(0,0,3);camera.transform.LookAt(Vector3.zero);camera.orthographic=true;camera.orthographicSize=.7f;
        preview.cam=camera;AccessTools.Field(typeof(EditCar_Preview),"car").SetValue(preview,car);var me=AccessTools.Field(typeof(EditCar_Preview),"me");object old=me.GetValue(null);me.SetValue(null,preview);
        Camera.onPreCull+=PlateState.PreparePreview;
        try { Render(camera,"plate-first-preview-frame.png"); }
        finally { Camera.onPreCull-=PlateState.PreparePreview;me.SetValue(null,old); }
        Check(Displays(car).Length==2&&Displays(car).Single(p=>p.Mount.side=="front").GetComponent<MeshRenderer>().sharedMaterials[1].color==Color.red,"The preview camera prepares the saved plate before its first captured frame");
        UnityEngine.Object.DestroyImmediate(previewObject);UnityEngine.Object.DestroyImmediate(camera.gameObject);
        AccessTools.Method(typeof(PlateState),"OnDisable").Invoke(state,null);
        var otherCar=ReadyCar("QA_LIFECYCLE_B");var other=PlateState.Ensure(otherCar);var otherLook=new PlateSettings();otherLook.Front.Text="SECOND";otherLook.Front.Frame=Color.blue;other.Commit(otherLook);
        AccessTools.Method(typeof(PlateState),"OnDisable").Invoke(other,null);AccessTools.Method(typeof(PlateState),"OnEnable").Invoke(state,null);
        Check(Displays(car).Length==2&&state.Committed.Equals(look)&&state.Active.Front.Text=="FIRSTFRAME","Switching A to B and back restores A without editing any settings");
        AccessTools.Method(typeof(PlateState),"OnEnable").Invoke(other,null);
        Check(Displays(otherCar).Length==2&&other.Active.Equals(otherLook)&&state.Active.Equals(look),"Switching cars keeps each vehicle's appearance separate");
        UnityEngine.Object.DestroyImmediate(Displays(car).Single(p=>p.Mount.side=="front").gameObject);state.RefreshNow();
        Check(Displays(car).Length==2&&Displays(car).Count(p=>p.Mount.side=="rear")==1&&state.Active.Equals(look),"A destroyed front plate is recreated without duplicating the rear or resetting its settings");
        var front=Displays(car).Single(p=>p.Mount.side=="front");var filter=front.GetComponent<MeshFilter>();UnityEngine.Object.DestroyImmediate(filter.sharedMesh);state.RefreshNow(true);
        Check(front.GetComponent<MeshFilter>().sharedMesh,"Lost plate mesh data is regenerated after geometry reload");
        front.gameObject.SetActive(false);state.RefreshNow(true);Check(front.gameObject.activeSelf,"Reloading the view reactivates an owned plate hidden by streaming");
        var draft=state.Model.Clone();var pose=state.Fallback("front");pose.parentPath="LOD1/Bumper";pose.sourcePath="LOD1/Bumper/Base Car Number";draft.mounts=new[]{pose};state.SetModel(draft);
        var lod=new GameObject("LOD1").transform;lod.SetParent(car.transform,false);var bumper=new GameObject("Bumper").transform;bumper.SetParent(lod,false);
        AccessTools.Method(typeof(Control),"EventAllMeshesLoaded").Invoke(car,null);
        Check(Displays(car).Single(p=>p.Mount.side=="front").transform.parent==bumper,"A mount binds to the real body detail when that detail arrives after initial creation");
        car.prefabName="QA_CHANGED_MODEL";PlateState.Ensure(car);
        Check(state.Model.id=="QA_CHANGED_MODEL"&&state.Active.Equals(new PlateSettings()),"A reused object resolves its final model identity and clears the preceding model's appearance");
        var empty=new GameObject("early identity");var late=empty.AddComponent<CarControl>();late.prefabName="QA_EARLY";var waiting=PlateState.Ensure(late);
        Check(Displays(late).Length==0,"Creation safely waits while the car view has not been assigned");
        late.prefabName="240SX";late.tr_view=empty.transform;late.view_LOD1=empty.transform;PlateState.Ensure(late);
        Check(waiting.Model.id=="240SX"&&Displays(late).Length==waiting.Model.mounts.Length&&Displays(late).Length>0,"Known model mounts appear when the view becomes ready even before fallback bounds exist");
        var delayed=ReadyCar("QA_DELAYED_FAILURE");delayed.tr_view=null;var retry=PlateState.Ensure(delayed);delayed.tr_view=delayed.transform;
        AccessTools.Field(typeof(PlateState),"failed").SetValue(retry,true);AccessTools.Field(typeof(PlateState),"retryAt").SetValue(retry,-1f);retry.RefreshNow();
        Check(Displays(delayed).Length==2,"An initialization failure is retried automatically without opening a settings panel");
        PlateXml.TryRead("<Car/>",out var reset);other.Commit(reset);Check(other.Active.Equals(new PlateSettings()),"A new native load without plate XML clears the previous pooled owner's appearance");
        UnityEngine.Object.DestroyImmediate(car.gameObject);UnityEngine.Object.DestroyImmediate(otherCar.gameObject);UnityEngine.Object.DestroyImmediate(empty);UnityEngine.Object.DestroyImmediate(delayed.gameObject);
    }
    private static int[] DisplayIds(CarControl car)=>Displays(car).Select(p=>p.GetInstanceID()).OrderBy(x=>x).ToArray();
    private static int[] MeshIds(CarControl car)=>Displays(car).Select(p=>p.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()).OrderBy(x=>x).ToArray();
    private static int[] MaterialIds(CarControl car)=>Displays(car).SelectMany(p=>p.GetComponent<MeshRenderer>().sharedMaterials).Select(m=>m.GetInstanceID()).OrderBy(x=>x).ToArray();
    private static int[] FaceIds(CarControl car)=>Displays(car).Select(p=>p.GetComponent<MeshRenderer>().sharedMaterials[0].mainTexture.GetInstanceID()).OrderBy(x=>x).ToArray();
    private static void VerifyPlatePreviewReuse()
    {
        var car=ReadyCar("QA_PREVIEW_REUSE");var bumper=new GameObject("Bumper");bumper.transform.SetParent(car.transform,false);
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);var plateMesh=PlateMesh.RoundedPlate(.52f,.11f,.006f);var embedded=new Mesh {name="Bumper with embedded stock plate"};
        embedded.CombineMeshes(new[]{new CombineInstance {mesh=cube.GetComponent<MeshFilter>().sharedMesh,transform=Matrix4x4.TRS(new Vector3(0,0,-.12f),Quaternion.identity,new Vector3(1.4f,.4f,.12f))},new CombineInstance {mesh=plateMesh,subMeshIndex=0,transform=Matrix4x4.identity},new CombineInstance {mesh=plateMesh,subMeshIndex=1,transform=Matrix4x4.identity}},true,true);
        UnityEngine.Object.DestroyImmediate(cube);UnityEngine.Object.DestroyImmediate(plateMesh);
        var filter=bumper.AddComponent<MeshFilter>();filter.sharedMesh=embedded;bumper.AddComponent<MeshRenderer>();
        var state=PlateState.Ensure(car);var model=state.Model.Clone();model.mounts=new[]{new PlateMount {side="front",parentPath="Bumper",sourcePath="fixture",position=new float[3],rotation=new[]{0f,0f,0f,1f},scale=new[]{1f,1f,1f},carPosition=new float[3],carRotation=new[]{0f,0f,0f,1f},carScale=new[]{1f,1f,1f}}};state.SetModel(model);
        Check(filter.sharedMesh!=embedded&&filter.sharedMesh.triangles.Length<embedded.triangles.Length,"The reuse fixture actually masks stock plate geometry embedded in a bumper");
        int bodyMesh=filter.sharedMesh.GetInstanceID();var displays=DisplayIds(car);var meshes=MeshIds(car);var materials=MaterialIds(car);var faces=FaceIds(car);var watch=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<200;i++){model.front.offset[0]=i*.001f;state.SetModel(model);}
        watch.Stop();
        Check(DisplayIds(car).SequenceEqual(displays)&&MeshIds(car).SequenceEqual(meshes)&&MaterialIds(car).SequenceEqual(materials)&&FaceIds(car).SequenceEqual(faces),"Two hundred pose edits reuse existing plate objects, meshes, materials and text textures");
        Check(filter.sharedMesh.GetInstanceID()==bodyMesh,"Pose editing keeps the same masked bumper instead of rebuilding its triangle data");
        state.GeometryChanged();state.RefreshNow();Check(filter.sharedMesh.GetInstanceID()==bodyMesh,"A view-ready notification does not remask an unchanged bumper");
        File.WriteAllText(Path.Combine(output,"preview-performance.txt"),"200 pose updates: "+watch.Elapsed.TotalMilliseconds.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)+" ms\nPlate objects, meshes, materials, textures and masked bumper instance all reused.\n");
        UnityEngine.Object.DestroyImmediate(car.gameObject);UnityEngine.Object.DestroyImmediate(embedded);
        var anchorCar=ReadyCar("QA_NATIVE_PLATE_ANCHOR");var anchor=new GameObject("Base Car Number");anchor.transform.SetParent(anchorCar.transform,false);var native=anchor.AddComponent<MeshRenderer>();var anchorState=PlateState.Ensure(anchorCar);var attached=anchorState.Model.Clone();attached.mounts=new[]{new PlateMount {side="front",parentPath="Base Car Number",sourcePath="stock-anchor",position=new float[3],rotation=new[]{0f,0f,0f,1f},scale=new[]{1f,1f,1f},carPosition=new float[3],carRotation=new[]{0f,0f,0f,1f},carScale=new[]{1f,1f,1f}}};anchorState.SetModel(attached);
        var display=Displays(anchorCar).Single(p=>p.Mount.side=="front");
        Check(anchor.activeSelf&&!native.enabled&&display.gameObject.activeInHierarchy&&display.GetComponent<MeshRenderer>().enabled,"Hiding the stock renderer keeps a replacement plate attached to Base Car Number visible");
        anchorState.ResetForPool();Check(native.enabled&&anchor.activeSelf,"Releasing plate tuning restores the native renderer without toggling its anchor object");UnityEngine.Object.DestroyImmediate(anchorCar.gameObject);
    }
    private static void VerifyMoveTool()
    {
        var car=ReadyCar("QA_MOVE_TOOL");car.transform.rotation=Quaternion.Euler(0,35,0);car.transform.localScale=new Vector3(1.3f,.9f,1.1f);
        var state=PlateState.Ensure(car);var model=state.Model.Clone();model.front.shape=1;state.SetModel(model);
        var plate=state.DisplayFor("front");var calibration=model.front;var origin=plate.transform.position;var axes=plate.OffsetWorldMatrix;
        var camera=new GameObject("Move tool camera").AddComponent<Camera>();camera.transform.position=origin+new Vector3(1,1,3);camera.transform.LookAt(origin);camera.aspect=1.6f;
        var viewport=new Rect(120,60,960,600);var center=PlateMoveTool.Project(camera,viewport,origin);
        var tool=new PlateMoveTool();var ids=MeshIds(car);var materials=MaterialIds(car);var textures=FaceIds(car);
        Check(tool.Hit(camera,viewport,plate,center)==-1,"The gizmo center selects free movement in the viewport");
        var click=new Event {type=EventType.MouseDown,button=0,mousePosition=center};
        tool.Handle(click,camera,viewport,plate,calibration,true,false);
        Check(!tool.Moving,"DEBUG controls exclude gizmo clicks even when overlapping the plate");
        tool.Handle(new Event {type=EventType.KeyDown,keyCode=KeyCode.G,mousePosition=center},camera,viewport,plate,calibration,false,true);
        Check(!tool.Moving,"Typing into a DEBUG field cannot trigger G movement");
        tool.Handle(new Event {type=EventType.KeyDown,keyCode=KeyCode.G,mousePosition=center},camera,viewport,plate,calibration,false,false);
        Check(tool.Moving&&tool.Axis==-1,"G starts free movement for the selected plate");
        var moved=center+new Vector2(32,-19);tool.Handle(new Event {type=EventType.MouseMove,mousePosition=moved},camera,viewport,plate,calibration,false,false);
        var expected=PlateMoveTool.PointerDelta(camera,viewport,origin,axes,-1,center,moved);
        state.SetModel(model);
        Check(Vector3.Distance(plate.transform.position,origin+axes.MultiplyVector(expected))<.0001f,"Mouse movement follows the camera plane with a rotated and scaled parent");
        tool.Handle(new Event {type=EventType.KeyDown,keyCode=KeyCode.Escape,mousePosition=moved},camera,viewport,plate,calibration,false,false);state.SetModel(model);
        Check(!tool.Moving&&Vector3.Distance(plate.transform.position,origin)<.0001f,"Escape cancels a move and restores its exact starting position");
        tool.Begin(calibration,plate,center,0,false);
        var pointX=PlateMoveTool.Project(camera,viewport,origin+axes.MultiplyVector(Vector3.right)*.1f);
        tool.Move(camera,viewport,pointX,false,false);state.SetModel(model);
        Check(calibration.offset[0]>.08f&&Math.Abs(calibration.offset[1])<.00001f&&Math.Abs(calibration.offset[2])<.00001f,"X movement changes only the mount X coordinate");
        tool.Finish(true);state.SetModel(model);
        tool.Begin(calibration,plate,center,0,false);tool.Move(camera,viewport,pointX,true,false);
        Check(calibration.offset[0]>.008f&&calibration.offset[0]<.012f,"Shift reduces movement sensitivity tenfold");tool.Finish(true);
        tool.Begin(calibration,plate,center,0,false);tool.Move(camera,viewport,center+(pointX-center)*.73f,false,true);
        Check(Math.Abs(calibration.offset[0]*100-Mathf.Round(calibration.offset[0]*100))<.0001f,"Ctrl snaps movement to one-centimeter increments");
        tool.Handle(new Event {type=EventType.KeyDown,keyCode=KeyCode.Y,mousePosition=center},camera,viewport,plate,calibration,false,false);
        Check(tool.Axis==1,"Y switches the active axis during G movement");
        tool.Handle(new Event {type=EventType.KeyDown,keyCode=KeyCode.Z,mousePosition=center},camera,viewport,plate,calibration,false,false);Check(tool.Axis==2,"Z switches to the mount depth axis");
        var cancelEvent=new Event {type=EventType.MouseDown,button=1,mousePosition=center};tool.Handle(cancelEvent,camera,viewport,plate,calibration,false,false);Check(!tool.Moving&&PlateDefaults.V(calibration.offset,Vector3.zero).sqrMagnitude<.00000001f,"Right mouse cancels movement including axis changes");
        tool.Handle(new Event {type=EventType.MouseDown,button=0,mousePosition=center},camera,viewport,plate,calibration,false,false);
        Check(tool.Moving,"Dragging the center begins mouse-controlled free movement");
        tool.Handle(new Event {type=EventType.MouseDrag,button=0,mousePosition=moved},camera,viewport,plate,calibration,false,false);
        tool.Handle(new Event {type=EventType.MouseUp,button=0,mousePosition=moved},camera,viewport,plate,calibration,false,false);
        Check(!tool.Moving&&PlateDefaults.V(calibration.offset,Vector3.zero).sqrMagnitude>0,"Releasing a dragged gizmo confirms the new position");
        tool.Begin(calibration,plate,moved,1,false);tool.Move(camera,viewport,moved+Vector2.up*12,false,false);
        var accepted=PlateDefaults.V(calibration.offset,Vector3.zero);tool.Handle(new Event {type=EventType.KeyDown,keyCode=KeyCode.Return,mousePosition=moved},camera,viewport,plate,calibration,false,false);
        Check(!tool.Moving&&PlateDefaults.V(calibration.offset,Vector3.zero)==accepted,"Enter confirms a keyboard-initiated move");
        state.SetModel(model);Check(MeshIds(car).SequenceEqual(ids)&&MaterialIds(car).SequenceEqual(materials)&&FaceIds(car).SequenceEqual(textures)&&state.Model.front.shape==1,"Gizmo movement preserves square geometry and reuses meshes, materials and textures");
        camera.transform.position=origin+axes.MultiplyVector(Vector3.forward).normalized*3;camera.transform.LookAt(origin);
        var depth=PlateMoveTool.PointerDelta(camera,viewport,origin,axes,2,center,center+Vector2.up*25);
        Check(!float.IsNaN(depth.z)&&Math.Abs(depth.z)>.001f&&depth.x==0&&depth.y==0,"Head-on Z-axis movement remains usable without division by zero");
        camera.orthographic=true;camera.orthographicSize=2;
        var delta=PlateMoveTool.PointerDelta(camera,viewport,origin,axes,-1,center,center+new Vector2(60,-20));
        Check(delta.sqrMagnitude>0&&!float.IsNaN(delta.x),"Free movement also supports orthographic preview cameras");
        PlateMoveTool.SetOffset(calibration,new Vector3(5,-9,4));Check(calibration.offset.All(v=>Math.Abs(v)==2),"Gizmo movement respects the model config position limits");
        UnityEngine.Object.DestroyImmediate(camera.gameObject);UnityEngine.Object.DestroyImmediate(car.gameObject);
    }
    private sealed class AllFields : Newtonsoft.Json.Serialization.DefaultContractResolver
    { protected override IList<Newtonsoft.Json.Serialization.JsonProperty> CreateProperties(Type type,Newtonsoft.Json.MemberSerialization members) => type.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Select(f=>{var p=base.CreateProperty(f,members);p.Readable=true;p.Writable=true;return p;}).ToList(); }
    private static void VerifyNativeUI()
    {
        string fixtures="Assets/NativeFixture";
        if(!Directory.Exists(fixtures))throw new Exception("Stage the native garage UI fixture first.");
        var sourceScripts=Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string,string>>(File.ReadAllText(fixtures+"/scripts.json"));
        var scripts=new Dictionary<string,string>();
        var runtime=MonoImporter.GetAllRuntimeMonoScripts().Concat(AssetDatabase.LoadAllAssetsAtPath("Assets/Plugins/ECT.TestGame.dll").OfType<MonoScript>()).Concat(AssetDatabase.LoadAllAssetsAtPath("Assets/Plugins/ECT.TestGameFirstpass.dll").OfType<MonoScript>()).ToArray();
        File.WriteAllLines(Path.Combine(output,"script-assets.txt"),runtime.Select(s=>s.name+" => "+s.GetClass()?.FullName));
        foreach(var script in runtime)
        {
            var type=script.GetClass();if(type==null||scripts.ContainsKey(type.Name))continue;
            if(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(script,out string guid,out long id))scripts[type.Name]="{fileID: "+id+", guid: "+guid+", type: 3}";
        }
        foreach(string path in Directory.GetFiles(fixtures,"*",SearchOption.AllDirectories).Where(p=>p.EndsWith(".prefab")||p.EndsWith(".asset")))
        {
            string original=File.ReadAllText(path);string updated=Regex.Replace(original,@"m_Script: \{fileID: -?\d+, guid: (\w+), type: 3\}",m=>sourceScripts.TryGetValue(m.Groups[1].Value,out var name)&&scripts.TryGetValue(name,out var reference)?"m_Script: "+reference:m.Value);
            if(updated!=original){File.WriteAllText(path,updated);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);}
        }
        var fixture=AssetDatabase.LoadAssetAtPath<GameObject>(fixtures+"/GameObject/CarGarageUI.prefab");Check(fixture&&fixture.GetComponent<CarGarageUI>(),"Real native garage prefab resolves against the game's compiled classes");
        var canvasObject=new GameObject("Native UI verification",typeof(RectTransform),typeof(Canvas));var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
        var canvasRect=(RectTransform)canvasObject.transform;canvasRect.sizeDelta=new Vector2(1920,1080);canvasRect.localScale=Vector3.one*.01f;
        var raw=canvasObject.AddComponent<RawImage>();raw.color=Color.clear;raw.raycastTarget=false;var gameUI=canvasObject.AddComponent<GameUI>();AccessTools.Field(typeof(GameUI),"img").SetValue(gameUI,raw);AccessTools.Field(typeof(GameUI),"me").SetValue(null,gameUI);
        var garage=UnityEngine.Object.Instantiate(fixture,canvasObject.transform,false).GetComponent<CarGarageUI>();garage.transform.localScale=Vector3.one;garage.gameObject.SetActive(true);
        var garageRect=(RectTransform)garage.transform;garageRect.anchorMin=Vector2.zero;garageRect.anchorMax=Vector2.one;garageRect.offsetMin=garageRect.offsetMax=Vector2.zero;
        var carObject=new GameObject("UI test car");var car=carObject.AddComponent<CarControl>();car.prefabName="UI_CAR";car.tr_view=carObject.transform;car.view_LOD1=carObject.transform;car.bounds=new Bounds(Vector3.zero,new Vector3(2,1,4));AccessTools.Field(typeof(Control),"_live").SetValue(car,1f);
        garage.car=car;var state=PlateState.Ensure(car);var tuning=carObject.AddComponent<VehicleTuningState>();AccessTools.Property(typeof(VehicleTuningState),"Car").SetValue(tuning,car,null);
        var garageSession=new GarageSession(tuning);var session=new PlateSession(state,garageSession);
        Check(session.CanEdit,"Native garage plate session can edit the selected living car");
        var parts=new EnhancedCarTuning.Appearance.Parts.BodyPartsSession(EnhancedCarTuning.Appearance.Parts.BodyPartsState.Ensure(car),garageSession);
        var other=new OtherGarageView(garage,parts,null,session);other.Build();
        var otherEntry=garage.root.Find("Main/Other").GetComponent<MenuButtonGroup>();var otherMenu=otherEntry.content;garage.root.Find("Main").gameObject.SetActive(false);otherMenu.gameObject.SetActive(true);
        var numberButton=garage.GetComponentsInChildren<MenuButtonGroup>(true).Single(b=>b.name=="ECT.Other.Plates");numberButton.SwithEvent.Invoke();other.Refresh();
        var bodyButton=garage.GetComponentsInChildren<MenuButtonGroup>(true).Single(b=>b.name=="ECT.Other.Body");
        Check(numberButton.gameObject.activeInHierarchy&&((RectTransform)numberButton.transform).sizeDelta==((RectTransform)bodyButton.transform).sizeDelta,"Other > Plates uses the same native size and style as Body");
        var view=(PlateGarageView)AccessTools.Field(typeof(OtherGarageView),"plateView").GetValue(other);
        var root=garage.transform.Find("ECT.PlateControls");
        Check(root&&root.gameObject.activeInHierarchy&&root.GetComponentsInChildren<MenuSliderOver>(true).Length==0,"Player plate panel opens without any position or rotation sliders");
        var input=root.GetComponentsInChildren<InputField>(true).Single();input.text="B456CD99";other.Flush();
        Check(state.Active.Front.Text=="B456CD99"&&state.Active.Rear.Text=="B456CD99","All tab edits both plate captions");
        root.GetComponentsInChildren<MenuButtonGroup>(true).Single(b=>b.name=="ECT.Plate.Target1").SwithEvent.Invoke();input.text="A111AA";other.Flush();
        Check(state.Active.Front.Text=="A111AA"&&state.Active.Rear.Text=="B456CD99","Front tab changes only the front caption");
        root.GetComponentsInChildren<MenuButtonGroup>(true).Single(b=>b.name=="ECT.Plate.Target2").SwithEvent.Invoke();
        root.GetComponentsInChildren<MenuButtonGroup>(true).Single(b=>b.name=="ECT.Plate.Font").SwithEvent.Invoke();
        Check(state.Active.Rear.Font==1&&state.Active.Front.Font==0,"Rear tab changes only the rear font");
        var noRear=state.Model.Clone();noRear.rear.enabled=false;state.SetModel(noRear);view.SyncImported();
        var visibilityButton=root.GetComponentsInChildren<MenuButtonGroup>(true).Single(b=>b.name=="ECT.Plate.Visible");visibilityButton.SwithEvent.Invoke();
        Check(state.Active.Rear.Visible&&!state.Active.Rear.UseModelVisibility,"Player can explicitly enable a plate absent from model defaults");visibilityButton.SwithEvent.Invoke();
        Check(!state.Active.Rear.Visible,"Player can independently hide the selected plate");visibilityButton.SwithEvent.Invoke();
        root.GetComponentsInChildren<MenuButtonGroup>(true).Single(b=>b.name=="ECT.Plate.Flag").SwithEvent.Invoke();
        Check(root.GetComponentsInChildren<MenuButtonGroup>(true).Count(b=>b.name.StartsWith("ECT.Plate.FlagRow"))==14,"Scrollable flag picker reuses 14 rows for the complete directory");
        var content=(RectTransform)AccessTools.Field(typeof(PlateGarageView),"content").GetValue(view);content.anchoredPosition=new Vector2(0,70);AccessTools.Method(typeof(PlateGarageView),"RefreshFlags").Invoke(view,null);
        var first=root.GetComponentsInChildren<MenuButtonGroup>(true).Single(b=>b.name=="ECT.Plate.FlagRow0");first.SwithEvent.Invoke();
        Check(state.Active.Rear.Flag==PlateFlags.All[1].Id&&state.Active.Front.Flag=="_0ru","A scrolled row applies its actual flag to the selected side");
        var camera=new GameObject("UI camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=5.4f;camera.aspect=16f/9;camera.transform.position=new Vector3(0,0,-20);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.13f,.15f,.17f);camera.cullingMask=1<<5;canvas.worldCamera=camera;
        foreach(var t in canvasObject.GetComponentsInChildren<Transform>(true))t.gameObject.layer=5;
        foreach(var group in canvasObject.GetComponentsInChildren<CanvasGroup>(true))group.alpha=1;
        Canvas.ForceUpdateCanvases();other.Refresh();Render(camera,"native-plates-ui.png");
        root.GetComponentsInChildren<MenuButtonGroup>(true).Single(b=>b.name=="ECT.Plate.Flag").SwithEvent.Invoke();other.Refresh();Canvas.ForceUpdateCanvases();Render(camera,"native-flags-ui.png");
        session.Cancel();Check(state.Active.Equals(state.Committed),"Cancelling the garage rolls back unsaved plate changes");
        // Exercise the new paint category with the same native picker template
        // used by the shipped body/glass controls.
        otherMenu.gameObject.SetActive(false);
        other.Refresh();
        var appearanceView=new GarageAppearanceView(garage,null);appearanceView.Build();
        var colors=garage.bodyColor.transform.parent;colors.gameObject.SetActive(true);
        var paint=new PlatePaintGarageView(garage,session,null);paint.Build();paint.Refresh();
        Check(paint.Entry.gameObject.activeInHierarchy&&paint.Entry.GetComponent<MenuButtonGroup>(),"Car paint contains the new native Plate category");
        var paintRows=garage.transform.Find("ECT.PlatePaint").GetComponentsInChildren<MenuButtonGroup>(true).ToArray();
        Check(paintRows.Length==3,"Plate paint exposes exactly frame, background and text parts");
        paint.Entry.GetComponent<MenuButtonGroup>().SwithEvent.Invoke();
        var picker=(MenuColorPicker)AccessTools.Field(typeof(PlatePaintGarageView),"picker").GetValue(paint);
        Check(picker,"Plate paint opens the real native color picker");
        // Edit-mode instantiation does not run the game's Awake lifecycle.
        UnityEngine.Object.DestroyImmediate(picker.GetComponent<EnhancedCarTuning.UI.ColorPickerHex>());
        picker.panel.rectTransform.sizeDelta=garage.bodyColor.picker.panel.rectTransform.sizeDelta;
        Canvas.ForceUpdateCanvases();AccessTools.Method(typeof(MenuColorPicker),"Awake").Invoke(picker,null);picker.SetMettalicEdit(false);
        EnhancedCarTuning.UI.ColorPickerHex.Attach(picker);
        AccessTools.Method(typeof(CarGarageUI),"ChangeNowActive").Invoke(garage,new object[]{false,false});paint.Refresh();
        Check(!colors.gameObject.activeInHierarchy&&colors.gameObject.activeSelf&&paint.IsOpen,"Native picker stays open when CarGarageUI hides its root during palette editing");
        picker.SetColor(Color.red);((Delegate)AccessTools.Field(typeof(MenuColorPicker),"eventUp").GetValue(picker)).DynamicInvoke();
        Check(state.Active.Front.Frame==Color.red&&state.Active.Rear.Frame==Color.red,"Frame paint applies independently to both plate frames");
        Check(Displays(car).All(p=>p.GetComponent<MeshRenderer>().sharedMaterials[1].color==Color.red),"The native palette callback updates both actual frame materials immediately");
        paintRows.Single(b=>b.name=="ECT.PlatePaint.1").SwithEvent.Invoke();picker.SetColor(Color.blue);paint.FlushPicker();
        Check(state.Active.Front.Background==Color.blue&&state.Active.Front.Frame==Color.red,"Background paint leaves the frame color unchanged");
        paintRows.Single(b=>b.name=="ECT.PlatePaint.2").SwithEvent.Invoke();picker.SetColor(Color.green);paint.FlushPicker();
        Check(state.Active.Front.Ink==Color.green&&state.Active.Rear.Ink==Color.green&&state.Active.Front.Background==Color.blue,"Text paint leaves frame and background unchanged");
        var paintedCamera=new GameObject("Painted plate camera").AddComponent<Camera>();paintedCamera.transform.position=new Vector3(0,-.12f,3);paintedCamera.transform.LookAt(new Vector3(0,-.12f,2));paintedCamera.orthographic=true;paintedCamera.orthographicSize=.18f;paintedCamera.clearFlags=CameraClearFlags.SolidColor;paintedCamera.backgroundColor=Color.gray;paintedCamera.cullingMask=1;
        var painted=Render(paintedCamera,"plate-painted-from-native-picker.png");
        Check(painted.Count(c=>c.r>150&&c.g<80&&c.b<80)>100&&painted.Count(c=>c.b>150&&c.r<80&&c.g<80)>1000&&painted.Count(c=>c.g>150&&c.r<80&&c.b<80)>100,"Native palette edits render a red frame, blue background and green text without waiting for LateUpdate");UnityEngine.Object.DestroyImmediate(paintedCamera.gameObject);
        AccessTools.Method(typeof(CarGarageUI),"ChangeNowActive").Invoke(garage,new object[]{true,false});
        paint.Refresh();foreach(var t in canvasObject.GetComponentsInChildren<Transform>(true))t.gameObject.layer=5;Canvas.ForceUpdateCanvases();Render(camera,"native-plate-paint-ui.png");paint.CloseEditor();
        session.Cancel();Check(state.Active.Equals(state.Committed),"Cancelling also rolls back plate paint");
        var bumper=new GameObject("Front_Bumper");bumper.transform.SetParent(carObject.transform,false);bumper.AddComponent<MeshRenderer>();
        var hiddenDefaults=state.Model.Clone();hiddenDefaults.front.enabled=hiddenDefaults.rear.enabled=false;state.SetModel(hiddenDefaults);var userVisible=state.Active.Clone();userVisible.Front.UseModelVisibility=false;userVisible.Front.Visible=true;userVisible.Front.Shape=1;state.Commit(userVisible);
        AccessTools.Field(typeof(CarGarageUI),"me").SetValue(null,garage);
        var debugObject=new GameObject("Debug verification");var debug=debugObject.AddComponent<PlateDebugMenu>();
        string debugPath=Path.Combine(output,"plate-debug.cfg");File.Delete(debugPath);
        debug.Initialize(new BepInEx.Configuration.ConfigFile(debugPath,true));
        var debugEnabled=(BepInEx.Configuration.ConfigEntry<bool>)AccessTools.Field(typeof(PlateDebugMenu),"enabledSetting").GetValue(debug);
        Check(!debugEnabled.Value,"Developer mount editor is disabled by default");
        var idsBeforeDebug=DisplayIds(car);var meshesBeforeDebug=MeshIds(car);var materialsBeforeDebug=MaterialIds(car);var facesBeforeDebug=FaceIds(car);var posesBeforeDebug=Displays(car).OrderBy(p=>p.Mount.side).Select(p=>p.transform.position).ToArray();
        AccessTools.Method(typeof(PlateDebugMenu),"Open").Invoke(debug,null);
        Check(Displays(car).All(p=>p.gameObject.activeInHierarchy&&p.GetComponent<MeshRenderer>().enabled),"Opening DEBUG shows both plates even when the model disables them by default");
        Check(DisplayIds(car).SequenceEqual(idsBeforeDebug)&&Displays(car).OrderBy(p=>p.Mount.side).Select(p=>p.transform.position).SequenceEqual(posesBeforeDebug),"Opening DEBUG keeps the existing plate objects and mounting poses");
        var window=AccessTools.Field(typeof(PlateDebugMenu),"window").GetValue(debug);
        var parents=(string[])AccessTools.Field(typeof(PlateDebugMenu),"parents").GetValue(debug);
        Check(window is BigCityLegacy.UI.LegacyUIWindow&&parents.Contains("Front_Bumper"),"DEBUG uses LegacyUIFramework and lists actual car detail bindings");
        var debugDraft=(PlateModel)AccessTools.Field(typeof(PlateDebugMenu),"draft").GetValue(debug);
        Check(debugDraft.front.shape==1&&state.Model.front.shape==1&&Math.Abs(state.DisplayFor("front").GetComponent<MeshFilter>().sharedMesh.bounds.size.x-.33f)<.001f,"DEBUG starts with the visible square format even when model defaults are long");
        for(int i=0;i<120;i++){debugDraft.front.offset[0]=i*.001f;AccessTools.Method(typeof(PlateDebugMenu),"Preview").Invoke(debug,null);}
        Check(DisplayIds(car).SequenceEqual(idsBeforeDebug)&&MeshIds(car).SequenceEqual(meshesBeforeDebug)&&MaterialIds(car).SequenceEqual(materialsBeforeDebug)&&FaceIds(car).SequenceEqual(facesBeforeDebug),"Continuous DEBUG position changes keep all plate render resources instead of recreating them");
        Check(state.Model.front.shape==1&&Math.Abs(state.DisplayFor("front").GetComponent<MeshFilter>().sharedMesh.bounds.size.x-.33f)<.001f,"Moving a square plate repeatedly preserves its square geometry and format");
        debugDraft.front.offset[0]=.12f;debugDraft.rear.shape=1;
        AccessTools.Method(typeof(PlateDebugMenu),"Preview").Invoke(debug,null);Check(state.Model.front.offset[0]==.12f&&state.Model.rear.shape==1,"DEBUG previews independent front pose and rear format");
        AccessTools.Method(typeof(PlateDebugMenu),"Close").Invoke(debug,null);Check(state.Model.front.offset[0]==0&&state.Active.Equals(state.Committed),"Closing DEBUG discards unsaved model defaults and restores player appearance");
        Check(state.Model.front.shape==0&&state.Active.Front.Shape==1&&Math.Abs(state.DisplayFor("front").GetComponent<MeshFilter>().sharedMesh.bounds.size.x-.33f)<.001f,"Closing DEBUG restores original model defaults while keeping the player square override");
        Check(Displays(car).Single(p=>p.Mount.side=="front").GetComponent<MeshRenderer>().enabled&&!Displays(car).Single(p=>p.Mount.side=="rear").GetComponent<MeshRenderer>().enabled,"Closing DEBUG restores the player's visible front and model-hidden rear plate");
        var shortcut=(BepInEx.Configuration.ConfigEntry<BepInEx.Configuration.KeyboardShortcut>)AccessTools.Field(typeof(PlateDebugMenu),"shortcut").GetValue(debug);Check(shortcut.Value.MainKey==KeyCode.F9,"DEBUG binds F9 through the configurable BepInEx shortcut");
        debug.Toggle();Check(!(bool)AccessTools.Field(typeof(PlateDebugMenu),"open").GetValue(debug),"The normal DEBUG toggle respects the disabled setting");
        string debugText=File.ReadAllText(debugPath).Replace("Enabled = false","Enabled = true");File.WriteAllText(debugPath,debugText);File.SetLastWriteTimeUtc(debugPath,DateTime.UtcNow.AddSeconds(3));AccessTools.Field(typeof(PlateDebugMenu),"nextConfigCheck").SetValue(debug,-1f);AccessTools.Method(typeof(PlateDebugMenu),"ReloadConfigIfChanged").Invoke(debug,null);
        Check(debugEnabled.Value,"Changing Enabled in the cfg is picked up without restarting the game");
        AccessTools.Field(typeof(CarGarageUI),"me").SetValue(null,null);var previewObject=new GameObject("DEBUG garage preview");var preview=previewObject.AddComponent<EditCar_Preview>();AccessTools.Field(typeof(EditCar_Preview),"car").SetValue(preview,car);AccessTools.Field(typeof(EditCar_Preview),"me").SetValue(null,preview);
        debug.Toggle();Check((bool)AccessTools.Field(typeof(PlateDebugMenu),"open").GetValue(debug)&&PlateDebugMenu.SelectedCar()==car,"DEBUG opens for the selected preview car without entering CarGarageUI tuning");debug.Toggle();Check(!(bool)AccessTools.Field(typeof(PlateDebugMenu),"open").GetValue(debug),"Pressing the DEBUG toggle again closes the editor");
        AccessTools.Field(typeof(EditCar_Preview),"me").SetValue(null,null);UnityEngine.Object.DestroyImmediate(previewObject);
        UnityEngine.Object.DestroyImmediate(debugObject);AccessTools.Field(typeof(CarGarageUI),"me").SetValue(null,null);
        AccessTools.Field(typeof(GameUI),"me").SetValue(null,null);UnityEngine.Object.DestroyImmediate(canvasObject);UnityEngine.Object.DestroyImmediate(carObject);UnityEngine.Object.DestroyImmediate(camera.gameObject);
    }
    private static Color32[] Render(Camera camera,string name)
    {
        var rt=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32);camera.targetTexture=rt;camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
        var texture=new Texture2D(1600,900,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,900),0,0);texture.Apply();var pixels=texture.GetPixels32();File.WriteAllBytes(Path.Combine(output,name),texture.EncodeToPNG());
        RenderTexture.active=previous;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(texture);rt.Release();UnityEngine.Object.DestroyImmediate(rt);return pixels;
    }
}
