using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
namespace Altitude.Editor
{
    public static class InspectActors
    {
        public static void Validate()
        {
            void Check(string file,string names)
            {
                var path="Assets/Altitude/Resources/"+file+".fbx";
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!model)throw new InvalidOperationException("Missing "+path);
                var nodes=model.GetComponentsInChildren<Transform>(true).Select(j=>j.name).ToArray();
                var missing=names.Split(' ').Where(needle=>nodes.Count(x=>x==needle)!=1).ToArray();
                Debug.Log("ALTITUDE HIERARCHY "+file+" "+string.Join(" ",nodes));
                if(missing.Length!=0)throw new InvalidOperationException(file+" missing or ambiguous joints "+string.Join(" ",missing));
            }
            Check("Gliders/Alpine","Pelvis Body Helmet Thigh_L Shin_L Ski_L UpperArm_L ForeArm_L Pole_L Thigh_R Shin_R Ski_R UpperArm_R ForeArm_R Pole_R");
            Check("Gliders/Chute","Lines Canopy");
            Check("Gliders/Swift","Pelvis Body Pack Helmet Thigh_L Shin_L UpperArm_L ForeArm_L Thigh_R Shin_R UpperArm_R ForeArm_R Wing_L Wing_R Tail");
            Check("Actors/Enduro","WheelRear WheelFront Fork Torso Pelvis Crank Head UpperArmL UpperArmR ForearmL ForearmR BootL BootR");
            Check("Actors/Scout","Propeller AileronL AileronR Rudder Elevator");
        }
    }
}
