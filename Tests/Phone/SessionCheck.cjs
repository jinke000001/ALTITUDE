// Functional checks against the local test host exclusively. Invitations only
// traverse anonymous pipe fd3. No request, exception or URL snapshots.
const {chromium}=require('../../.work/Phone/node_modules/playwright-core');
const {spawn}=require('node:child_process');
const {once}=require('node:events');
const {createInterface}=require('node:readline');
const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
let stage='bootstrap';
const expect=(pass,message)=>{stage=message;if(!pass) throw Error()};
async function until(test,label,ms=2200) {
 const before=performance.now();
 while (!test()) {
   expect(performance.now()-before<ms,label);
   await delay(5);
 }
}
async function withHost(run) {
 stage='boot a loopback-only test host';
 const host=spawn('.work/Phone/loopback',['--short'],{stdio:['pipe','pipe','ignore','pipe']});
 const scan=createInterface({input:host.stdio[3]});
 const messages=createInterface({input:host.stdout});
 let current={flags:0,axes:[]};
 messages.on('line',line=>{
  const [type,...fields]=line.split(' ');
  if(type==='state')current={flags:+fields[0],axes:fields.slice(3,7).map(Number)};
 });
 try {
   const [code]=await Promise.race([once(scan,'line'),delay(4000).then(()=>{throw Error()})]);
   expect(code.startsWith('http://127.0.0.1:'),'loopback origin only');
   await run(code,()=>current);
 } finally {
   host.stdin.end('stop\n');
   if(host.exitCode===null) await once(host,'exit');
 }
}
(async()=>{
 const browser=await chromium.launch({executablePath:'/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',args:['--no-first-run']});
 try {
  const ctx=await browser.newContext({viewport:{width:844,height:390},hasTouch:true,isMobile:true});
  const page=await ctx.newPage();
  // Delay the page's first WebSocket so each state can be inspected independently.
  await page.addInitScript(()=>{
   const WebSocketType=window.WebSocket;
   window.WebSocket=function(address){window.socketAddress=address;return {close(){}}};
   window.openTestPeer=function(kind){
    return new Promise(done=>{
     const peer = new WebSocketType(window.socketAddress);
     function randomHex(size){return Array.from(crypto.getRandomValues(new Uint8Array(size)),b=>b.toString(16).padStart(2,'0')).join('')}
     let sequence=0;
     peer.onopen=()=>{
       const token=kind==='wrong-code'?randomHex(32):secret;
       peer.send('a1|'+token+'|'+(kind==='different-client'?randomHex(16):id))
     };
     peer.onerror=()=>done('wire error');
     peer.onclose=()=>done('closed');
     peer.onmessage=e=>{
      const [type,beat]=e.data.split('|');
      if(type!=='h'){done(type);peer.close();return}
      window.activePeer=peer;
      window.suspendTestPeer=()=>peer.send(['p',beat,++sequence,Math.floor(performance.now()*1000),0,0,0,0,10,100].join('|'));
      peer.send(['p',beat,++sequence,Math.floor(performance.now()*1000),0,0,0,0,0,100].join('|'));
      done('online')
     };
     setTimeout(()=>done('timeout'),1000);
    })
   }
  });
  await withHost(async(code,state)=>{
   stage='open in same origin';
   const response=await page.goto(code,{timeout:2000});
   expect(response.ok(),'GET root allowed');
   const endpoint=await page.evaluate(()=>socketAddress);
   expect(endpoint.startsWith('ws://127.0.0.1:'),'hosted page declares a loopback socket only');
   expect(!page.url().includes('#'),'fragment removed');
   const other=await ctx.newPage();
   stage='disallow different page origin';
   const foreign=await other.evaluate(endpoint=>new Promise(done=>{
    const peer=new WebSocket(endpoint);
    peer.onopen=()=>{done('open');peer.close()};
    peer.onerror=()=>done('refused');
    setTimeout(()=>done('timeout'),600)
   }),endpoint);
   expect(foreign==='refused'&&state().flags===8,'unexpected origin cannot pair');
   await other.close();
   const pair=kind=>page.evaluate(k=>openTestPeer(k),kind);
   expect(await pair('wrong-code')==='invalid','unknown code rejected');
   expect(await pair('first')==='online','first session accepted');
   await until(()=>state().flags===1,'code consumed');
   expect(await pair('different-client')==='busy','second client blocked');
   expect(await pair('first')==='wait','live duplicate deferred');
   expect(state().flags===1,'active session retained');
   console.log('PASS browser Origin, invalid code, consumed code, other client and live duplicate');
   stage='test deliberate suspend';
   await page.evaluate(()=>suspendTestPeer());
   await until(()=>state().flags===4&&state().axes.every(v=>v===0),'neutral on suspend');
   expect(await pair('different-client')==='busy','second client still blocked offline');
   expect(await pair('first')==='online','same client rejoined');
   await until(()=>state().flags===5,'rejoin requires center');
   await page.evaluate(()=>suspendTestPeer());
   await until(()=>state().flags===36,'lapsed reconnect window');
   expect(state().axes.every(v=>v===0),'expired offline state has no controls');
   console.log('PASS same-tab rejoin locked pending centering, 1.2s fixture reconnect window expires to neutral');
  });
  await withHost(async(_,state)=>{
   await until(()=>state().flags===8,'fresh session awaiting first pair');
   await until(()=>state().flags===32,'unclaimed code expired');
   console.log('PASS unused invitation expired after short fixture lifetime');
  });
 } finally {await browser.close()}
})().catch(()=>{console.error('FAIL:',stage);process.exitCode=1});
