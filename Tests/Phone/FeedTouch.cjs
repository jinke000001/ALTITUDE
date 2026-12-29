// Private IPC only. Process standard input receives an in-memory QR raster,
// then test gestures. The actual HTTP client remains unmodified.
const {chromium}=require('../../.work/Phone/node_modules/playwright-core');
const {spawn}=require('node:child_process');
const {once}=require('node:events');
let browser,page,session;
const points=new Map();
const touch=(type)=>session.send('Input.dispatchTouchEvent',{type,touchPoints:[...points.values()]});
async function point(id,n) {
 const r=await page.locator('#'+id).boundingBox();
 if(!r)throw Error();
 return {x:r.x+r.width/2,y:r.y+r.height/2,id:n};
}
async function open(raster) {
 const decoder=spawn('.work/Phone/feed-check',['--read-touch'],{stdio:['pipe','ignore','ignore','pipe']});
 const ready=once(decoder,'exit');
 decoder.stdin.end(raster);
 const parts=[];
 for await(const chunk of decoder.stdio[3])parts.push(chunk);
 if((await ready)[0]!==0)throw Error();
 const url=Buffer.concat(parts).toString('utf8');
 browser=await chromium.launch({executablePath:'/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',args:['--no-first-run']});
 const ctx=await browser.newContext({viewport:{width:844,height:390},hasTouch:true,isMobile:true});
 page=await ctx.newPage();
 session=await ctx.newCDPSession(page);
 await page.goto(url,{timeout:2100});
}
async function cancel() {
 if(!points.size)return;
 points.clear();
 await touch('touchCancel');
}
async function gesture(line) {
 const [op,a,b]=line.split(' ');
 switch(op) {
  case 'tap':
   await page.evaluate(code=>{
     const id=({2:'right',3:'go',5:'reset',8:'center',12:'vehicle'})[code];
     document.getElementById(id).click();
   },a);
   break;
  case 'pedal':{
   const id=a==='1'?2:a==='2'?3:4;
   if(b==='1') {
    points.set(id,await point(a==='1'?'gas':a==='2'?'brake':'trick',id));
    await touch('touchStart');
   } else if(points.has(id)) {
    if(points.size===1)await cancel();
    else {
     points.get(id).x=418;
     await touch('touchMove');
    }
   }
   break;
  }
  case 'grip':{
   if(+a===0&&+b===0) {await cancel();break}
   if(!points.has(1)) {
    points.set(1,await point('stick',1));
    await touch('touchStart');
   }
   const pos=await point('stick',1);
   pos.x+=a*2;pos.y+=b*3;
   points.set(1,pos);
   await touch('touchMove');
   break;
  }
  case 'checkCenter': {
   const centered=await page.evaluate(()=>!!stick&&gas===0&&brake===0&&x===0&&y===0);
   process.stdout.write(centered?'at-center\n':'off-center\n');
   break;
  }
  case 'suspend':
   await page.evaluate(()=>window.dispatchEvent(new Event('blur')));
   await cancel();
   break;
  case 'resume':
   await page.evaluate(()=>window.dispatchEvent(new Event('focus')));
   break;
  case 'sample':
   if(a==='0')await page.evaluate(()=>ws.onmessage=null);
   break;
 }
}
(async()=>{
 let data=Buffer.alloc(0);
 for await (const bytes of process.stdin){
  data=Buffer.concat([data,bytes]);
  if(!page){
   const expected=1+data[0]*data[0]*4;
   if(data.length<expected)continue;
   await open(data.subarray(0,expected));
   data=data.subarray(expected);
  }
  let n;
  while((n=data.indexOf(10))!==-1) {
   await gesture(data.subarray(0,n).toString().trim());
   data=data.subarray(n+1);
  }
 }
})().catch(()=>{process.exitCode=2}).finally(async()=>{if(browser)await browser.close()});
