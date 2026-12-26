// Harness-only replacement. Even if construction or a case fails, a CSP denies
// every connection. There is no connection code, IP address or actual endpoint.
window.testing=true;window.mockCalls=0;window.pageErrors=0;window.jump=0;
window.testSituation="__SITUATION__";
window.addEventListener("error",e=>{window.pageErrors++;e.preventDefault()});
const originalNow=performance.now.bind(performance);
Object.defineProperty(performance,"now",{value:()=>originalNow()+window.jump});
Object.defineProperty(window,"WebSocket",{value:class Stub {
  constructor(){
    window.mockCalls++;
    this.readyState=1;this.bufferedAmount=0;
    if(testSituation==="blocked")throw new DOMException("Synthetic denial","SecurityError");
    setTimeout(()=>{
      if(testSituation==="online")this.onmessage?.({data:"h|1|0|0|0|0|0|0|0|1"});
      if(testSituation==="used")this.onmessage?.({data:"expired"});
    },5);
  }
  close(){this.readyState=3}
  send(){}
}});
