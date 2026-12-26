// Run from project root with Node 26. Tests upstream v0.10.0 in memory without
// launching a public server, persisting a token or creating a local CA.
import {registerHooks} from "node:module";
import ts from "../../.work/Phone/node_modules/typescript/lib/typescript.js";
import {readFileSync} from "node:fs";
import {strict as assert} from "node:assert";
import {createHash} from "node:crypto";
const root = new URL("../../.work/Phone/phone-wand-0.10.0/",import.meta.url);
const pkg = JSON.parse(readFileSync(new URL('package.json',root)));
assert.equal(pkg.version, '0.10.0');
assert.equal(pkg.license, 'MIT');
const archiveHash=createHash("sha256").update(readFileSync(new URL("../wand.tgz",root))).digest('hex');
assert.equal(archiveHash,"16e0291b405d1064e36bc90f6b8bc837d69d0be61e2d52c901da5c9bcb7e8760");
console.log("Upstream",pkg.version,pkg.license,"archive SHA256",archiveHash);
registerHooks({
 resolve(spec,ctx,next) {
   if(spec==="@phone-wand/core") return {shortCircuit:true,url:new URL("packages/core/src/index.ts",root).href};
   if(ctx.parentURL?.startsWith(root.href)&&spec.startsWith(".")&&spec.endsWith(".js"))
      return {shortCircuit:true,url:new URL(spec.slice(0,-3)+".ts",ctx.parentURL).href};
   return next(spec,ctx);
 },
 load(url,ctx,next) {
   if(url.startsWith(root.href)&&url.endsWith(".ts")) return {shortCircuit:true, format:"module",
     source:ts.transpileModule(readFileSync(new URL(url),"utf8"),{compilerOptions:{target:ts.ScriptTarget.ES2022,module:ts.ModuleKind.ESNext}}).outputText};
   return next(url,ctx)
 }
});
const {Session} = await import(new URL("packages/relay/src/session.ts",root).href);
const {simulate} = await import(new URL("packages/relay/src/virtual.ts",root).href);
const {eulerToQuat} = await import("@phone-wand/core");
const opts = {key:"",maxPlayers:1,joinUrl:"",qrUrl:"",version:pkg.version};
const smoke = new Session(opts);
let poses=0,calibrations=0;
smoke.addApp({send(m){if(m.type==="pose") poses++;if(m.type==="calibrated") calibrations++;}});
const stop = simulate(smoke,1,"");
await new Promise(res=>setTimeout(res,750));stop();
assert.ok(poses>2&&calibrations>0);
console.log("PASS upstream simulate() in-process 750 ms", {poses,calibrations});
let now=100;
const s=new Session({...opts,now:()=>now});
let buttons=[],states=[],seq=[];
const app=s.addApp({send(m){ if(m.type==="button")buttons.push(m.down); if(m.type==="player")states.push(m.player.state); if(m.type==="pose")seq.push(m.seq); }});
s.appMessage(app,{type:"configure",smoothing:false});
const p=s.addPhone({transport:"ws",send(){},close(){}});
const send=m=>s.phoneMessage(p,m);
send({type:"hello",name:"simulation",sensor:"deviceorientation"});
send({type:"ready"});
const pose=n=>send({type:"pose",seq:n,ts:now,q:eulerToQuat(0,0,0)});
pose(1);send({type:"recentre"});pose(3);pose(2);pose(3);
assert.deepEqual(seq,[1,3]);console.log("PASS out-of-order and duplicate poses ignored");
const button=down=>send({type:"button",button:"primary",down});
button(true);button(false);button(true);
assert.deepEqual(buttons,[true,false,true]);
for (const gap of [320,500,501,600]) {
 now=100+gap;s.tick();
 console.log("Virtual silent period",gap,"ms", "state",states.at(-1), "throttle still held",buttons.at(-1));
}
s.phoneClosed(p);
assert.equal(buttons.at(-1),false);
console.log("PASS close released buttons. No iPhone, Unity, Safari or real Wi-Fi was simulated as a pass.");
