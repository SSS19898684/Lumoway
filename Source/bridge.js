(()=>{
 if(self!==top || !['www.bilibili.com','guide.test'].includes(location.hostname))return;
 const send=(type,data={})=>chrome.webview.postMessage({type,...data});
 let v,currentId, options={}, ctx, stream, node, src, mode=false, lastFrame=0, nextAudioTry=0, resetAt=0;
 let canvas=document.createElement('canvas'),paint=canvas.getContext('2d');
 let css=document.createElement('style');
 css.textContent='html[data-guide] {overflow:hidden!important;background:#000!important} html[data-guide] body *:not([data-route]){visibility:hidden!important} html[data-guide] [data-route]{visibility:visible!important;opacity:1!important;filter:none!important;clip-path:none!important;transform:none!important;contain:none!important;transition:none!important;overflow:visible!important;z-index:2147483647!important} html[data-guide] video[data-route]{position:fixed!important;inset:0!important;margin:0!important;padding:0!important;width:100vw!important;height:100vh!important;max-width:none!important;max-height:none!important;object-fit:contain!important;background:black!important}';
 // The site can start playback before the first config message and reuse a video across parts.
 function holdPlayback(video){
   if(window.__lumowayWait&&!video.paused)video.pause();
 }
 document.addEventListener('play',e=>{
   if(e.target instanceof HTMLVideoElement)holdPlayback(e.target);
 },true);
 document.addEventListener('playing',e=>{
   if(e.target instanceof HTMLVideoElement&&!e.target.paused&&!window.__lumowayWait)send('playing');
 },true);
 // Only a user action in the player should release the hold. Selecting a part is not play.
 function allowPlay(e){
   if(!window.__lumowayWait||!e.isTrusted)return;
   if(e.type==='keydown'){
     if(e.altKey||e.ctrlKey||e.metaKey||!['Space','KeyK'].includes(e.code)||
        e.target.closest('input,textarea,[contenteditable=true]'))return;
   }else if(!e.target.closest('video,.bpx-player-ctrl-play,.bpx-player-video-wrap,.bpx-player-video-state,.bpx-player-video-perch,.bpx-player-dm-wrap,[aria-label="播放"]'))return;
   window.__lumowayWait=false;
 }
 document.addEventListener('click',allowPlay,true);
 document.addEventListener('keydown',allowPlay,true);
 const endCard=document.createElement('div');
 endCard.style.cssText='position:fixed;top:50%;left:50%;transform:translate(-50%,-50%);pointer-events:none;z-index:2147483647;background:rgba(12,22,38,.9);color:#fff1c6;padding:10px 20px;border-radius:14px;font:bold 20px/1.5 "Microsoft YaHei UI",sans-serif';
 // The WebView has its own HWND. Draw the scrubber inside it so the video never resizes.
 const bar=document.createElement('div');
 bar.id='lumoway-progress';
 bar.style.cssText='position:fixed;z-index:2147483647;bottom:0;left:0;right:0;display:none';
 const ui=bar.attachShadow({mode:'open'});
 ui.innerHTML=`<style>
   div{display:flex;align-items:center;gap:9px;padding:14px 12px 7px;color:white;
     background:linear-gradient(transparent,rgba(5,14,27,.92));font:12px/18px "Segoe UI",sans-serif;
     font-variant-numeric:tabular-nums;text-shadow:0 1px 3px #000}
   input{flex:1;min-width:0;margin:0;height:18px;cursor:pointer;accent-color:#58ead6}
 </style><div><span></span><input type="range" aria-label="视频进度" min="0" step="0.1"><span></span></div>`;
 const slider=ui.querySelector('input'),[elapsed,total]=ui.querySelectorAll('span');
 function stamp(t){
   const pad=n=>String(Math.floor(n)).padStart(2,'0');
   return (t>=3600?Math.floor(t/3600)+':':'')+pad(t/60%60)+':'+pad(t%60);
 }
 slider.oninput=()=>{
   if(mode&&v&&Number.isFinite(v.duration)){
     v.currentTime=slider.valueAsNumber;
     elapsed.textContent=stamp(v.currentTime);
   }
 };
 for(const event of ['click','dblclick','keydown','pointerdown'])bar.addEventListener(event,e=>e.stopPropagation());
 function progress(){
   const show=mode&&options.hover&&v&&Number.isFinite(v.duration)&&v.duration>0;
   if(!show){if(bar.isConnected)bar.remove();return}
   if(!bar.isConnected){document.documentElement.append(bar);bar.style.display='block'}
   slider.max=v.duration;
   if(!slider.matches(':active'))slider.value=v.currentTime;
   elapsed.textContent=stamp(slider.valueAsNumber);
   total.textContent=stamp(v.duration);
 }
 function focus(on){
   document.querySelectorAll('[data-route]').forEach(n=>n.removeAttribute('data-route'));
   mode=on && !!v;
   document.documentElement.toggleAttribute('data-guide',mode);
   if(mode){
     if(!css.isConnected)document.head.append(css);
     for(let n=v;n&&n!==document.documentElement;n=n.parentElement)n.setAttribute('data-route','');
   }
 }
 function stop(){
   if(node){node.onaudioprocess=null;node.disconnect()} src?.disconnect();
   // For a MediaStream source captureStream can expose the original video track.
   const sourceTracks=v?.srcObject?.getTracks?.()??[];
   stream?.getTracks().forEach(t=>{if(!sourceTracks.includes(t))t.stop()}); ctx?.close().catch(()=>{});
   node=src=ctx=stream=null;
 }
 async function capture(){
   nextAudioTry=performance.now()+5000;
   try{
     if(v.srcObject?.getAudioTracks?.().length===0)return;
     stream=v.captureStream();
     if(!stream.getAudioTracks().length)throw Error("没有可读取的音轨");
     ctx=new AudioContext({sampleRate:16000});
     src=ctx.createMediaStreamSource(stream);
     node=ctx.createScriptProcessor(1024,1,1);
     node.onaudioprocess=e=>{
       if(!v||v.paused||v.seeking)return;
       let f=e.inputBuffer.getChannelData(0),s='';
       for(let x of f){let k=Math.max(-32768,Math.min(32767,Math.round(x*32767)));s+=String.fromCharCode(k&255,(k>>8)&255)}
       send('pcm',{data:btoa(s),time:v.currentTime});
     };
     src.connect(node);node.connect(ctx.destination);
     await ctx.resume();
   }catch(e){stop();send('warn',{text:'音轨不可用 · '+e.message})}
 }
 // Probe the cyan player arrow at the two common map centres, never the whole video.
 // Keep the current layout on menus, cuts or ambiguous frames.
 let layoutId,large=false,votes=0,nextProbe=0;
 const probe=document.createElement('canvas');
 probe.width=probe.height=32;
 const sensor=probe.getContext('2d',{willReadFrequently:true});
 function hasArrow(cx,cy,side){
   sensor.drawImage(v,cx-side/2,cy-side/2,side,side,0,0,32,32);
   const pixels=sensor.getImageData(0,0,32,32).data;
   let count=0,x=0,y=0;
   for(let i=0;i<1024;i++){
     const r=pixels[4*i],g=pixels[4*i+1],b=pixels[4*i+2];
     if(b>185&&g>155&&b-r>110&&g-r>85){count++;x+=i%32;y+=Math.floor(i/32)}
   }
   return count>=24&&count<=320&&Math.abs(x/count-16)<7&&Math.abs(y/count-16)<7;
 }
 function mapCrop(now){
   if(!options.autoMap||!v.videoWidth)return options.crop;
   if(layoutId!==options.autoMap){
     layoutId=options.autoMap;large=options.crop[0]===0;votes=nextProbe=0;
   }
   const w=v.videoWidth,h=v.videoHeight;
   if(now>=nextProbe){
     nextProbe=now+600;
     try{
       const normal=hasArrow(w*167/1920,h*125/1080,w*.036);
       const enlarged=hasArrow(w*.15,w*.15,w*.096);
       votes=normal!==enlarged&&large!==enlarged?votes+1:0;
       if(votes>=2){large=enlarged;votes=0}
     }catch{votes=0}
   }
   return large?[0,0,.30,.30*w/h]:[60/1920,18/1080,214/1920,214/1080];
 }
 // The video and the PiP have different dimensions. Sample the original video
 // at a low rate until the host confirms a stable boundary or sets a manual crop.
 let probeAt=0,probeRevision=-1,probeTime=-1;
 const scan=document.createElement('canvas'), reader=scan.getContext('2d');
 function probeMap(now){
   if(!options.probe||!v.videoWidth||v.readyState<2||v.seeking||v.ended)return;
   // A paused menu cannot provide two independent frames.
   if(options.revision===probeRevision&&(now<probeAt||Math.abs(v.currentTime-probeTime)<.12))return;
   probeRevision=options.revision;probeAt=now+950;probeTime=v.currentTime;
   const height=Math.round(800*v.videoHeight/v.videoWidth);
   if(height<180||height>1000)return;
   scan.width=800;scan.height=Math.ceil(height*.68);
   try{
     reader.drawImage(v,0,0,800,height);
     send('probe',{revision:options.revision,url:location.href,height,data:scan.toDataURL('image/jpeg',.90).split(',')[1]});
   }catch{probeAt=now+5000}
 }
 function frame(crop,full=false,reference=false){
   if(!v?.videoWidth)return;
   let [x,y,w,h]=crop, W=v.videoWidth,H=v.videoHeight;
   canvas.width=reference?Math.min(W,1920):full?960:Math.min(420,Math.ceil(w*W));
   canvas.height=Math.min(reference?1200:900,Math.round(h*H*canvas.width/(w*W)));
   try{
     paint.drawImage(v,x*W,y*H,w*W,h*H,0,0,canvas.width,canvas.height);
     send(reference?'reference':full?'still':'map',{revision:options.revision,url:location.href,data:canvas.toDataURL('image/jpeg',.91).split(',')[1]});
   }catch{lastFrame=performance.now()+4000;send('warn',{text:'该视频限制画面读取'})}
 }
 chrome.webview.addEventListener('message',e=>{
   const m=e.data;
   if(m.op==='config'){
     options=m;
     if(!m.autoMap)layoutId=null;
     if(mode!==!!m.pip)focus(m.pip);
     if(!m.voice)stop();
     if(m.pip)endCard.remove();
   }
   if(m.op==='ending'){
     if(!m.text||mode)endCard.remove();
     else{endCard.textContent=m.text;if(!endCard.isConnected)document.documentElement.append(endCard)}
   }
   if(m.op==='hover')options.hover=m.hover;
   if(m.op==='config'||m.op==='hover')progress();
   if(!v)return;
   if(['play','pause','toggle'].includes(m.op)){
     holdPlayback(v);
     if(m.op==='toggle'||m.manual)window.__lumowayWait=false;
     const pause=m.op==='toggle'?!v.paused:m.op==='pause'||!!window.__lumowayWait;
     if(v.paused!==pause){
       if(pause)v.pause();
       else v.play().catch(()=>send('warn',{text:'请返回网页点击一次播放'}));
     }
   }
   if(m.op==='seek'||m.op==='skip'){
     const target=m.op==='skip'?v.currentTime+m.delta:m.time;
     v.currentTime=Math.max(0,Math.min(v.duration||1e8,target));
   }
   if(m.op==='rate')v.playbackRate=m.rate;
   if(m.op==='reference')frame([0,0,1,1],true,true);
   if(m.op==='still')frame([0,0,1,1],true);
 });
 let catalogUrl="";
 setInterval(()=>{
   let next=[...document.querySelectorAll('video')].sort((a,b)=>(b.videoWidth*b.videoHeight)-(a.videoWidth*a.videoHeight))[0];
   if(next!==v){
     stop();v=next;focus(options.pip);
     if(v){
       v.addEventListener('seeking',()=>send('seek'));
       v.addEventListener('waiting',e=>{if(e.target===v)send('waiting')});
       v.addEventListener('ended',e=>{if(e.target===v&&currentId&&v.ended)send('finished',{url:currentId})});
       v.addEventListener('emptied',stop);
       v.addEventListener('pause',()=>send('state',{paused:true}));
       v.addEventListener('play',e=>send('state',{paused:e.target.paused}));
     }
   }
   progress();
   if(!v)return;
   holdPlayback(v);
   let now=performance.now();
   if(mode&&!v.hasAttribute('data-route'))focus(true);
   if(options.voice&&!v.paused&&v.readyState>=2&&now>nextAudioTry){
     if(!ctx||!stream?.getAudioTracks().some(t=>t.readyState==='live')){stop();capture()}
     else if(ctx.state==='suspended')ctx.resume().catch(()=>{});
   }
   if(options.crop&&now-lastFrame>85){lastFrame=now;frame(mapCrop(now));probeMap(now)}
   if(now>resetAt){
     resetAt=now+220;
     if(!v.ended&&v.readyState>=1)currentId=location.href;
     // A retained mask alone doesn't mean playback is blocked. PiP hides the page via visibility.
     const login=v.paused&&!v.ended&&[...document.querySelectorAll('.bili-mini-mask')].some(mask=>{
       const box=mask.getBoundingClientRect(), style=getComputedStyle(mask);
       return box.width>80&&box.height>60&&box.right>0&&box.bottom>0&&box.x<innerWidth&&box.y<innerHeight&&
         style.opacity!=='0'&&style.pointerEvents!=='none'&&(mode||style.visibility==='visible')&&
         !!(mask.querySelector('iframe[src*="passport.bilibili.com"],.bili-mini-login')||/扫码登录|密码登录|短信登录|登录后继续/.test(mode?mask.textContent:mask.innerText));
     });
     const data=window.__INITIAL_STATE__?.videoData;
     const partTotal=data?.bvid && location.pathname.includes('/'+data.bvid) ?
       (data.pages?.length || (Number.isInteger(data.videos)?data.videos:0)) : 0;
     let catalog={};
     if(partTotal&&data.pages?.length&&catalogUrl!==location.href&&v.readyState>=1){
       catalogUrl=location.href;
       catalog={pages:data.pages.map(p=>({part:p.part||'',duration:Math.round(Number(p.duration)||0)})),
         author:data.owner?.name||''};
     }
     send('tick',{url:location.href,login,partTotal,...catalog,title:document.querySelector('h1')?.innerText||document.title,
       time:v.currentTime||0,duration:isFinite(v.duration)?v.duration:0,paused:v.paused,seeking:v.seeking,rate:v.playbackRate,ready:v.readyState});
   }
 },50);
})();
