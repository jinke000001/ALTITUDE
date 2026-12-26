using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Altitude.Editor
{
    public static class SummitBuild
    {
        public const string ScenePath="Assets/Altitude/Scenes/Echo.unity", Pipeline="Assets/Altitude/Settings/Summit.asset";
        public const string Renderer="Assets/Altitude/Settings/SummitForward.asset";
        public const string ReflectRenderer="Assets/Altitude/Settings/SummitReflect.asset";
        public static void Configure()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit play mode first.");
            Directory.CreateDirectory("Assets/Altitude/Settings");Directory.CreateDirectory("Assets/Altitude/Scenes");
            AssetDatabase.Refresh();
            var postData=AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if(!postData)throw new InvalidOperationException("Missing URP post resources");
            var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Renderer);
            if(!data){
                data=ScriptableObject.CreateInstance<UniversalRendererData>();
                data.name="SummitForward";
                AssetDatabase.CreateAsset(data,Renderer);
                var size=ScriptableObject.CreateInstance<TargetSize>();size.name="Actual render dimensions";
                AssetDatabase.AddObjectToAsset(size,data);
                data.rendererFeatures.Add(size);EditorUtility.SetDirty(data);
            }
            if(!data.rendererFeatures.Any(f=>f is ScreenSpaceAmbientOcclusion)){
                var ssao=ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name="ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(ssao,data);
                data.rendererFeatures.Add(ssao);
                EditorUtility.SetDirty(data);
            }
            if(data.postProcessData==null){
                data.postProcessData=postData;
                EditorUtility.SetDirty(data);
            }
            // Dedicated lightweight renderer (index 1) for wet-road and paint reflection
            // sub-cameras so they never pay for SSAO or extra depth prepasses.
            var reflectData=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(ReflectRenderer);
            if(!reflectData){
                reflectData=ScriptableObject.CreateInstance<UniversalRendererData>();
                reflectData.name="SummitReflect";
                reflectData.postProcessData=postData;
                AssetDatabase.CreateAsset(reflectData,ReflectRenderer);
                EditorUtility.SetDirty(reflectData);
            }
            var urp=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Pipeline);
            if(!urp){
                urp=UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(urp,Pipeline);
            }
            urp.supportsHDR=true;urp.msaaSampleCount=4;urp.renderScale=1;
            urp.shadowDistance=240;urp.shadowCascadeCount=4;
            urp.cascade4Split=new Vector3(.055f,.16f,.42f);
            urp.supportsCameraOpaqueTexture=false;
            urp.supportsCameraDepthTexture=true;
            var settings=new SerializedObject(urp);
            void Int(string name,int v){var p=settings.FindProperty(name);if(p!=null)p.intValue=v;}
            void Flag(string name,bool v){var p=settings.FindProperty(name);if(p!=null)p.boolValue=v;}
            var list=settings.FindProperty("m_RendererDataList");
            if(list!=null){
                list.arraySize=2;
                list.GetArrayElementAtIndex(0).objectReferenceValue=data;
                list.GetArrayElementAtIndex(1).objectReferenceValue=reflectData;
            }
            Flag("m_MainLightShadowsSupported",true); Flag("m_SoftShadowsSupported",true);
            Int("m_MainLightShadowmapResolution",4096);
            Int("m_PrefilteringModeScreenSpaceOcclusion",1);
            Flag("m_PrefilterSSAOKeywords",false);
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            // Keep a second explicit 75% internal / 100% output render asset in this build.
            const string upscale="Assets/Altitude/Resources/Display/SummitScaled.asset";
            if(!AssetDatabase.IsValidFolder("Assets/Altitude/Resources/Display"))
                AssetDatabase.CreateFolder("Assets/Altitude/Resources","Display");
            var scaled=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(upscale);
            if(!scaled){
                scaled=UnityEngine.Object.Instantiate(urp);
                scaled.name="SummitScaled";
                AssetDatabase.CreateAsset(scaled,upscale);
            }else EditorUtility.CopySerialized(urp,scaled);
            scaled.name="SummitScaled";scaled.renderScale=.75f;
            var alt=new SerializedObject(scaled);
            alt.FindProperty("m_ScalingMode").intValue=1;
            var priority=alt.FindProperty("m_UpscalerPriority");
            priority.arraySize=2;
            var first=priority.GetArrayElementAtIndex(0);
            first.FindPropertyRelative("upscalerId").stringValue="amd.fsr1";
            first.FindPropertyRelative("upscalerName").stringValue="FidelityFX Super Resolution 1.0";
            alt.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(scaled);
            GraphicsSettings.defaultRenderPipeline=urp;
            QualitySettings.renderPipeline=urp;
            QualitySettings.vSyncCount=0;
            PlayerSettings.companyName="Zheyun";
            PlayerSettings.productName="ALTITUDE";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,"local.zheyun.altitude");
            PlayerSettings.defaultScreenWidth=1920;
            PlayerSettings.defaultScreenHeight=1080;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.resizableWindow=true;PlayerSettings.runInBackground=true;
            PlayerSettings.colorSpace=ColorSpace.Linear;
            PlayerSettings.macRetinaSupport=true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneOSX,new[]{GraphicsDeviceType.Metal});
            EditorUserBuildSettings.SetPlatformSettings("Standalone","OSXUniversal","Architecture","ARM64");
            var ps=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var input=ps.FindProperty("activeInputHandler");
            if(input!=null){input.intValue=1;ps.ApplyModifiedPropertiesWithoutUndo();}
            AssetDatabase.SaveAssets();
            Debug.Log("ALTITUDE CONFIGURED "+urp.name+" "+Application.unityVersion);
        }
        [MenuItem("Altitude/01  Create handling scene")]
        public static void Create()
        {
            Configure();
            if(File.Exists(ScenePath)){Reopen();return;}
            if(SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Unsaved scene; refusing to replace.");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var game=new GameObject("ALTITUDE • 折云山").AddComponent<AltitudeGame>();
            game.provingBuild=true;
            game.chase=new GameObject("Chase").AddComponent<Camera>();
            game.chase.tag="MainCamera";game.chase.gameObject.AddComponent<AudioListener>();
            game.chase.transform.position=new Vector3(0,2.71f,-7.1f);
            game.chase.transform.rotation=Quaternion.Euler(8,0,0);
            game.testSign=new GameObject("Echo • turn marker").transform;
            var path=new MountainPath(true);
            game.testSign.SetPositionAndRotation(path.Point(14,1.3f),path.Rotation(14));
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException(ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            AssetDatabase.SaveAssets();Reopen();
        }
        static AltitudeGame Load()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play");
            if(SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save current scene first");
            EditorSceneManager.OpenScene(ScenePath);
            return UnityEngine.Object.FindAnyObjectByType<AltitudeGame>();
        }
        [MenuItem("Altitude/02  Move marker off the driving line")]
        public static void Move()
        {
            var g=Load();
            var path=new MountainPath(true);
            g.testSign.SetPositionAndRotation(path.Point(14,-5.3f),path.Rotation(14));
            EditorSceneManager.MarkSceneDirty(g.gameObject.scene);
            EditorSceneManager.SaveScene(g.gameObject.scene,ScenePath);
            Reopen();
        }
        public static void Reopen()
        {
            var g=Load();
            Debug.Log($"ALTITUDE REOPENED {SceneManager.GetActiveScene().path} marker={g.testSign.position} lab={g.provingBuild}");
        }
        public static void EnableRally()
        {
            var g=Load();g.provingBuild=false;
            EditorSceneManager.MarkSceneDirty(g.gameObject.scene);
            EditorSceneManager.SaveScene(g.gameObject.scene,ScenePath);Reopen();
        }
        public static void Rally(){Configure();EnableRally();Mac();}
        public static void Play(){Reopen();EditorApplication.EnterPlaymode();}
        [MenuItem("Altitude/03  Build Mac")]
        public static void Mac()
        {
            InspectActors.Validate();
            var game=Load();
            var version=File.Exists(".work/build-id")?File.ReadAllText(".work/build-id").Trim():"0.0.1";
            if(!System.Text.RegularExpressions.Regex.IsMatch(version,@"^[0-9]+\.[0-9]+\.[0-9]+$"))throw new ArgumentException("Invalid build number.");
            string target=Path.GetFullPath($"Builds/{version}/ALTITUDE.app");
            if(Directory.Exists(target))throw new IOException("Build already exists. Change .work/build-id: "+target);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            PlayerSettings.bundleVersion=version;
            AssetDatabase.SaveAssets();
            var b=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{ScenePath},locationPathName=target,target=BuildTarget.StandaloneOSX,
                options=BuildOptions.StrictMode
            });
            var s=b.summary;
            Debug.Log($"ALTITUDE BUILT {version} {s.result} {s.totalSize} bytes errors={s.totalErrors} warnings={s.totalWarnings} {s.totalTime.TotalSeconds:F1}s");
            if(s.result!=BuildResult.Succeeded)throw new Exception(s.result.ToString());
        }
    }
}
