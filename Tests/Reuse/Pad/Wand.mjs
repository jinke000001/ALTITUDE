// Reuse the pinned TypeScript loader and run its existing smoke test first.
import "../../Phone/PhoneWandCheck.mjs";
import {spawnSync} from "node:child_process";
import {strict as assert} from "node:assert";
const root=new URL("../../../.work/Phone/phone-wand-0.10.0/",import.meta.url);
const {Session}=await import(new URL("packages/relay/src/session.ts",root).href);
const {qmul,qaxis}=await import("@phone-wand/core");
const d=Math.PI/180;
for(const pause of [undefined,220]) {
 let now=110,seq=0;
 const lines=[];
 console.log("SIM upstream Session pauseAfter="+(pause===undefined?"default":pause)+" ms, smoothing off");
 const opts={key:"",joinUrl:"",qrUrl:"",version:"0.10.0",maxPlayers:1,now:()=>now,pauseAfter:pause};
 const session=new Session(opts);
 const app=session.addApp({send(m){lines.push(JSON.stringify(m));}});
 session.appMessage(app,{type:"configure",smoothing:false});
 const peer=session.addPhone({transport:"ws",send(){},close(){}});
 const send=m=>session.phoneMessage(peer,m);
 send({type:"hello",name:"synthetic",sensor:"deviceorientation"});
 send({type:"ready"});
 for(const side of [1,-1]){
   function pose(turn,pull) {
     now+=1000/60;
     const q=qmul(qaxis([0,1,0],-side*(56+pull)*d),qaxis([0,0,1],-turn*d));
     send({type:"pose",seq:++seq,ts:now,q});
     if(seq%37===0) {
       send({type:"pose",seq,ts:now,q});
       send({type:"pose",seq:seq-1,ts:now,q});
     }
   }
   function verify(turn,pull){lines.push(["#angles",seq,turn,pull].join(" "));}
   function state(note,held,active){lines.push(["#state",note,held,active].join(" "));}
   pose(0,0);
   send({type:"recentre"});
   for(let i=0;i<120;i++){
     const x=26*Math.sin(i*.24),y=15*Math.sin(i*.07);
     pose(x,y);verify(x,y);
   }
   pose(22,11);verify(22,11);
   send({type:"button",button:"primary",down:true});
   send({type:"button",button:"primary",down:true});
   const last=now;
   for(const gap of [220,221,320,500,501]){
     now=last+gap;session.tick();
     const active=Number(gap<=(pause??500));
     state(gap+"ms",active,active);
   }
   pose(13,5);verify(13,5);
   state("new-pose-without-manual-center",0,1);
 }
 session.phoneClosed(peer);
 lines.push("#state disconnected 0 0");
 const result=spawnSync(process.env.WAND_DOTNET,[process.env.WAND_DLL],{input:lines.join("\n")+"\n",encoding:"utf8",shell:false});
 process.stdout.write(result.stdout||"");
 assert.equal(result.status,0,"local .NET check failed");
}
console.log("No real device, relay HTTP, Unity player, credentials or third-party service.");
