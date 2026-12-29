using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
namespace Altitude
{
    // A frame can contain several complete taps. InputAction sees each down
    // edge, unlike polling one bool per key per graphics frame. Never enqueue
    // pedals, connection choices, confirmation, reset or gameplay controls.
    public sealed class MenuEdges : IDisposable
    {
        readonly Queue<int> queued=new Queue<int>(8);
        readonly InputActionMap group=new InputActionMap("Mountain choices");
        readonly Func<bool> enabled;
        public MenuEdges(Func<bool> menu)
        {
            enabled=menu;
            void Edge(string key,int code){
                var action=group.AddAction(key,InputActionType.Button,"<Keyboard>/"+key);
                action.performed+=_=>{
                    if(enabled()&&queued.Count<8)queued.Enqueue(code);
                };
            }
            Edge("leftArrow",-1);Edge("rightArrow",1);
            Edge("a",-1);Edge("d",1);Edge("l",2);Edge("v",3);
            for(int n=1;n<=5;n++)Edge(n.ToString(),10+n);
            group.Enable();
        }
        public int Take()=>queued.Count==0?0:queued.Dequeue();
        public void Clear()=>queued.Clear();
        public void Dispose(){group.Disable();group.Dispose();Clear();}
    }
}
