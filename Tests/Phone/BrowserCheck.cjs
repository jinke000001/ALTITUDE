// Run the real touch page on a loopback-only host. No stored QR codes, browser profiles, or user sessions.
const {chromium} = require('../../.work/Phone/node_modules/playwright-core');
const {spawn} = require('node:child_process');
const {createInterface} = require('node:readline');
const {once} = require('node:events');
const assert = require('node:assert/strict');
const {performance} = require('node:perf_hooks');
const delay = ms => new Promise(resolve => setTimeout(resolve,ms));
const redact = s => String(s).replace(/https?:\/\/[^\s)]+/g,'<address>').replace(/[0-9a-f]{32,}/ig,'<secret>');
const server = spawn('.work/Phone/loopback',process.env.FULL_ROUTES==='1'?['--full-routes']:[],{stdio:['pipe','pipe','inherit','pipe']});
const scan = createInterface({input:server.stdio[3]});
const lines = createInterface({input:server.stdout});
let state = [], actions = [], err = [], pairedAt = performance.now();
const last = () => state.at(-1)||[];
lines.on('line',line=>{
 const [key,...rest]=line.split(' ');
 if(key==='state')state.push(rest.map(Number));
 if(key==='action')actions.push(Number(rest[0]));
 if(key==='FAIL')err.push('test host failed');
});
const next = (screen,sport) => server.stdin.write([screen,sport].join(' ')+'\n');
async function waitFor(test,name,timeout=2200){
 const until=performance.now()+timeout;
 while(!test()){
  if(performance.now()>until)throw Error(name+' timed out, last '+last().join(' ')+', actions '+actions.join(' ')+', page errors '+err.join(' '));
  await delay(5)
 }
}
(async()=>{
 const [url]=await Promise.race([once(scan,'line'),delay(5000).then(()=>{throw Error('QR timeout')})]);
 assert.ok(url.startsWith('http://127.0.0.1:'));
 const browser=await chromium.launch({executablePath:'/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',args:['--no-first-run']});
 try {
  const ctx=await browser.newContext({viewport:{width:844,height:390},deviceScaleFactor:1,hasTouch:true,isMobile:true});
  const page=await ctx.newPage();
  page.on('pageerror',e=>err.push(redact(e.message)));
  const cdp=await ctx.newCDPSession(page);
  const touch=(type,...touchPoints)=>cdp.send('Input.dispatchTouchEvent',{type,touchPoints});
  async function point(id,n=1){
    const r=await page.locator('#'+id).boundingBox();if(!r)throw Error('not visible '+id);
    return {x:r.x+r.width/2,y:r.y+r.height/2,id:n}
  }
  async function tap(id,code){
    await delay(110);
    const n=actions.length;
    await page.locator('#'+id).tap({timeout:1600});
    if(code!==undefined)await waitFor(()=>actions[n]===code,'action '+code+' from '+id)
  }
  async function snap(name){await page.screenshot({path:'Evidence/Phone/'+process.env.SERIES+'-'+name+'.png'})}
  async function fits(){
   const escaped=await page.evaluate(()=>Array.from(document.querySelectorAll('button:not([hidden]),#summary,#stick,#guide')).filter(e=>{
    const r=e.getBoundingClientRect();if(!r.width||!r.height)return false;
    return r.left < -1||r.top< -1||r.right>innerWidth+1||r.bottom>innerHeight+1||e.scrollHeight>e.clientHeight+3||e.scrollWidth>e.clientWidth+3;
   }).map(e=>e.id));
   assert.deepEqual(escaped,[],'layout overflow')
  }
  pairedAt=performance.now();
  const response=await page.goto(url,{timeout:3000});
  assert.match(response.headers()['cache-control'],/no-store/);
  assert.match(response.headers()['content-security-policy'],/frame-ancestors 'none'/);
  await waitFor(()=>last()[0]===1,'connect');
  await page.locator('#sheet').waitFor({state:'visible',timeout:1500});
  console.log('PASS local QR decoded -> HTTP -> WebSocket, touch session',Math.round(performance.now()-pairedAt),'ms (not iPhone)');
  assert.ok(!page.url().includes('#'),'secret absent from visible URL');
  if(process.env.FIVE_SPORTS==='1')return await require('./FiveTouch.cjs')({page,cdp,point,touch,tap,snap,next,last,delay,waitFor,err});
  await snap('menu');await fits();
  await tap('vehicle',12);
  const firstChoice=actions.length;
  await touch('touchStart',await point('vehicle',5));
  await touch('touchCancel');
  await delay(110);
  assert.equal(actions.length,firstChoice,'cancelled vehicle gesture');
  await touch('touchStart',await point('vehicle',5));
  next(0,3);await waitFor(()=>last()[2]===3,'switch while holding vehicle button');
  await page.waitForFunction(()=>document.querySelector('#vehicle span').textContent==='换机');
  await touch('touchEnd');await delay(140);
  assert.equal(actions.length,firstChoice,'held switch cannot carry over to another sport');
  await tap('vehicle',12);
  console.log('PASS vehicle switch, cancellation, crossing menu boundaries and intentional new press');
  await tap('left',1);next(0,0);await waitFor(()=>last()[2]===0,'return for navigation');
  await tap('right',2);next(0,3);await waitFor(()=>last()[2]===3,'sport change');
  await tap('left',1);next(0,0);await waitFor(()=>last()[2]===0,'back to rally');
  await tap('aux',9);
  await tap('center',8);await waitFor(()=>last()[0]===3,'calibrate');
  await tap('go',3);next(1,0);
  await page.locator('#play').waitFor({state:'visible',timeout:1800});await snap('rally');await fits();
  let failures=0;
  for(const id of ['stick','stickTitle','stickHelp']){
   const p=await point(id,1);
   await touch('touchStart',p);
   await delay(55);
   const q=await point('nub',1);
   const d=Math.hypot(q.x-p.x,q.y-p.y);
   console.log(id,'pointer-to-indicator displacement',d.toFixed(2),'CSS px');
   if(d>4)failures++;
   await snap('anchor-'+id);
   await touch('touchCancel');await delay(100);
  }
  assert.equal(failures,0,'The initial thumb marker belongs under the finger');
  console.log("PASS initial marker for every target");
  let stick=await point('stick',1), gas=await point('gas',2), brake=await point('brake',3);
  await touch('touchStart',stick,gas);
  await waitFor(()=>last()[5]===1,'gas held during countdown');
  next(2,0);await waitFor(()=>last()[1]===2&&last()[5]===1,'gas held through start');
  await delay(80);
  stick.x+=53;stick.y+=38;
  await touch('touchMove',stick,gas);
  await waitFor(()=>last()[3]>55&&last()[4]>40&&last()[5]===1,'drag to steer and pitch while pressing gas');
  await touch('touchStart',stick,gas,brake);
  await waitFor(()=>last()[3]>55&&last()[4]>40&&last()[5]===1&&last()[6]===1,'three fingers');
  await snap('triple');
  gas.x=410;
  await touch('touchMove',stick,gas,brake);
  await waitFor(()=>last()[5]===0&&last()[6]===1,'pedal dragged out');
  await touch('touchCancel');
  await waitFor(()=>last().slice(3,7).every(x=>x===0),'touch cancel');
  console.log('PASS three simultaneous touches, two axes, pedal exits and touchcancel');
  gas=await point('gas',2);
  for(let i=0;i<20;i++){
   await touch('touchStart',gas);
   await waitFor(()=>last()[5]===1,'gas press '+i);
   await touch('touchEnd');
   await waitFor(()=>last()[5]===0,'gas release '+i);
  }
  console.log('PASS 20 real browser touch releases, no retained gas');
  await tap('reset',5);await tap('pause',4);next(3,0);
  await page.locator('#sheet').waitFor({state:'visible',timeout:1500});await snap('paused');
  await tap('go',3);next(2,0);await page.locator('#play').waitFor({state:'visible'});
  const trick=await point('trick',4);
  await touch('touchStart',gas,trick);await waitFor(()=>last()[5]===1&&last()[8]===1,'gas and handbrake before switch');
  next(2,3);await waitFor(()=>last()[0]===1&&last()[5]===0&&last()[8]===0,'switch clears controls');
  await touch('touchEnd');next(3,3);
  await tap('center',8);await tap('go',3);next(2,3);
  await page.locator('#play').waitFor({state:'visible',timeout:1500});await snap('flight');await fits();
  console.log('PASS switch invalidates calibration, clear before resume');
  await touch('touchStart',gas,trick);await waitFor(()=>last()[5]===1&&last()[8]===1,'gas and roll before blur');
  const start=performance.now();
  await page.evaluate(()=>window.dispatchEvent(new Event('blur')));
  await waitFor(()=>last()[0]===4&&last()[5]===0&&last()[8]===0,'release on blur');
  console.log('PASS browser blur injected / took',Math.round(performance.now()-start),'ms from injection to observed neutral + lost');
  next(5,3);await touch('touchEnd');
  await page.evaluate(()=>window.dispatchEvent(new Event('focus')));
  await waitFor(()=>last()[0]===5&&last()[5]===0,'reconnect');
  await delay(150);
  assert.equal(last()[0],5,'loss stays latched');
  await snap('reconnect');
  await tap('center',8);await waitFor(()=>last()[0]===3,'recenter');assert.equal(last()[5],0);
  await tap('go',3);next(2,3);await page.locator('#play').waitFor({state:'visible'});
  await touch('touchStart',gas,trick);await waitFor(()=>last()[5]===1&&last()[8]===1,'gas and roll before silence');
  const muted=performance.now();
  await page.evaluate(()=>{const old=ws.onmessage;ws.onmessage=null;setTimeout(()=>ws.onmessage=old,550)});
  await waitFor(()=>last()[0]===4&&last()[5]===0&&last()[8]===0,'release after silence',500);
  console.log('PASS simulated 550 ms pause / took',Math.round(performance.now()-muted),'ms from pause to observed neutral + lost');
  next(5,3);await waitFor(()=>last()[0]===5,'reconnected after gap');
  await delay(160);assert.equal(last()[5],0);await touch('touchEnd');
  for(let attempt=1;attempt<=3;attempt++){
   await tap('center',8);await tap('go',3);next(2,3);
   await page.locator('#play').waitFor({state:'visible',timeout:1600});
   await touch('touchStart',gas,trick);await waitFor(()=>last()[5]===1&&last()[8]===1,'gas and roll before socket interruption '+attempt);
   const dropped=performance.now();
   await page.evaluate(()=>ws.close());
   await waitFor(()=>last()[0]===4&&last().slice(3,7).every(x=>x===0)&&last()[8]===0,'socket closed while held',500);
   const elapsed=Math.round(performance.now()-dropped);
   next(5,3);await touch('touchEnd');
   await waitFor(()=>last()[0]===5,'rejoin same tab '+attempt);
   await delay(130);assert.equal(last()[0],5);assert.equal(last()[5],0);
   console.log('PASS injected socket close',attempt,'/ observed neutral + lost after',elapsed,'ms, reconnect locked');
  }
  await tap('center',8);await tap('go',3);next(4,3);
  await page.locator('#sheet').waitFor({state:'visible'});await snap('result');await tap('go',6);await tap('right',7);
  for (const [w,h] of [[667,275],[844,305],[932,430]]) {
   await page.setViewportSize({width:w,height:h});
   next(0,3);await delay(110);await fits();if(w===667)await snap('small-menu');
   next(2,3);await delay(110);await fits();if(w===667)await snap('small-play');
  }
  next(0,0);await delay(120);await page.setViewportSize({width:393,height:852});await delay(150);await snap('portrait');
  assert.deepEqual(err,[]);
  console.log('PASS menu, pause, retry, reset, recovery, route changes and portrait / landscape layouts');
 } finally {await browser.close()}
})().catch(e=>{console.error(redact(e.message));process.exitCode=1}).finally(()=>{server.stdin.end('stop\n')});
