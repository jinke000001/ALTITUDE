// Chromium CDP-generated touch events, simulated safe insets, no real iPhone.
const assert=require('node:assert/strict');
module.exports=async function five({page,cdp,point,touch,tap,snap,next,last,delay,waitFor,err}){
 const routes=[0,1,2,3,4,6,5];
 const labels=['刹车/油门','刹车/收身','减速/压车','减速/加速','减速/开伞','左键/右键','刹车/油门'];
 const sizes=[[568,230,0,0],[667,275,0,0],[844,305,47,21],[874,402,59,21],[932,430,59,21]];
 let failures=0;
 const expect=(ok,label)=>{if(!ok){console.log('FAIL',label);failures++}};
 async function geometry(sport,stage,width,height,edge,bottom){
  const [insetL,insetR,insetB,targets,overflow]=await page.evaluate(()=>{
   const list=[...document.querySelectorAll('button:not([hidden]),#summary,#stick,#guide')].filter(e=>e.clientWidth>0);
   const targets=list.filter(e=>e.tagName==='BUTTON'||e.id==='stick').map(e=>e.getBoundingClientRect());
   const cut=list.filter(e=>e.scrollHeight>e.clientHeight+3||e.scrollWidth>e.clientWidth+3);
   return [Math.min(...targets.map(t=>t.left)),innerWidth-Math.max(...targets.map(t=>t.right)),
     innerHeight-Math.max(...targets.map(t=>t.bottom)),Math.min(...targets.map(t=>Math.min(t.width,t.height))),cut.map(e=>e.id)];
  });
  const id=sport+' '+stage+' '+width+'x'+height;
  expect(insetL>=Math.max(23,edge+7)&&insetR>=Math.max(23,edge+7)&&insetB>=Math.max(15,bottom+6),id+' safe margin');
  expect(targets>=41.9,id+' smallest button >=42px');
  expect(!overflow.length,id+' overflow '+overflow.join(','));
  if(sport===0)console.log('SIM',id,'left/right/bottom',insetL,insetR,insetB,'smallest target',targets);
 }
 async function resize(width,height,edge,bottom){
   await page.setViewportSize({width,height});
   await cdp.send('Emulation.setSafeAreaInsetsOverride',{insets:{top:0,left:edge,right:edge,bottom}});
   await delay(36);
 }
 for(const s of routes){
   if(s!==0)await tap('right',2);
   next(0,s);
   await waitFor(()=>last()[2]===s&&last()[0]===1,'menu, calibration required');
   await page.locator('#sheet').waitFor({state:'visible'});
   await delay(95);
   expect(await page.locator('#go').isDisabled(),'start locked before center, sport '+s);
   expect(await page.locator('#aux').isVisible() === (s<5),'show mode for timed events only, sport '+s);
   for(const size of sizes){
    await resize(...size);
    await geometry(s,'menu',...size);
    if(s===0 && size[0]===568)await snap('narrow-menu');
   }
   await tap('center',8);
   await waitFor(()=>last()[0]===3,'center');
   await tap('go',3);
   next(s===5?2:1,s);
   await page.locator('#play').waitFor({state:'visible'});
   const labelsNow=await page.evaluate(()=>['brake','gas'].map(id=>document.getElementById(id).innerText.trim()).join('/'));
   expect(labelsNow===labels[s],'sport '+s+' '+labelsNow+' expected '+labels[s]);
   expect(await page.locator('#reset').isVisible()===(s!==5),'reset availability during play '+s);
   for(const size of sizes){
    const [w,h,edge]=size;
    await resize(...size);
    await geometry(s,'play',...size);
    if(s===4 && (w===568||w===874))await snap('wing-'+w);
    if(s===2 && w===568)await snap('bike-'+w);
    if(s===0){
     await touch('touchStart',{id:4,x:edge+3,y:h*0.62});
     await delay(42);
     expect((await page.locator('#guide').innerText()).includes('内侧'),'gutter help '+w);
     assert.ok(last().slice(3,7).every(x=>x===0),'gutter produces no input');
     if(w===844)await snap('gutter');
     await touch('touchEnd');
    }
    const p=await point('stick',1),gas=await point('gas',2),brake=await point('brake',3);
    await touch('touchStart',p,gas);
    await waitFor(()=>last()[5]===1,'right pedal');
    if(w===568 && s!==5){
     next(2,s);
     await waitFor(()=>last()[1]===2&&last()[5]===1,'countdown press survives start');
    }
    const box=await page.locator('#stick').boundingBox();
    const radius=Math.min(78,box.width*.27,box.height*.37);
    const delta=0.75*radius;
    const plus={id:p.id,x:p.x+delta,y:p.y+delta};
    const minus={id:p.id,x:p.x-delta,y:p.y-delta};
    await touch('touchMove',plus,gas);
    await waitFor(()=>last()[3]>60&&last()[4]>60&&last()[5]===1&&last()[6]===0,'right and pull');
    await touch('touchStart',plus,gas,brake);
    await waitFor(()=>last()[3]>60&&last()[4]>60&&last()[5]===1&&last()[6]===1,'3 finger input');
    if(s===3&&w===874)await snap('plane-3-fingers');
    await touch('touchMove',minus,{...gas,x:w/2},brake);
    await waitFor(()=>last()[3]<-60&&last()[4]<-60&&last()[5]===0&&last()[6]===1,'opposite + brake + drag gas out');
    await touch('touchCancel');
    await waitFor(()=>last().slice(3,7).every(x=>x===0),'cancel releases all');
   }
   await tap('pause',4);next(3,s);
   await page.locator('#sheet').waitFor({state:'visible'});
   await tap('right',7);next(0,s);
   await waitFor(()=>last()[1]===0,'home');
   console.log('SIM sport',s,labelsNow, '·',sizes.length,'viewport sizes. Signs, both pedals, cancellation and return to menu passed.');
 }
 assert.deepEqual(err,[]);
 console.log(failures?'FAIL':'PASS',failures,'expectations failed. Chromium local simulation only.');
 if(failures)process.exitCode=2;
};
