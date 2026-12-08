// Injected only by the desktop executable into its own authenticated top-level page.
// Keep the real status labels and navigation nodes: their bindings and keyboard
// behavior still belong to product-app.js. No browser stylesheet is modified.
(() => {
  const mount = () => {
    const app=document.getElementById('app'),bar=app?.querySelector('.nav'),title=app?.querySelector('.chrome');
    if(!bar||!title||document.getElementById('windowCommands'))return;
    const style=document.createElement('style');
    style.textContent = `
html,body {padding:0!important;margin:0!important;min-width:0!important;min-height:0!important;background:#fff!important}
#app {box-sizing:border-box!important;margin:0!important;padding:0!important;width:100%!important;max-width:none!important;min-width:0!important;height:100vh!important;max-height:none!important;min-height:0!important;border:0!important;border-radius:0!important;box-shadow:none!important}
#app>.nav {display:flex!important;flex:none!important;align-items:center!important;height:44px!important;min-height:44px!important;gap:12px!important;padding:0 140px 0 12px!important;background:#f9fbf9!important;app-region:drag;-webkit-app-region:drag}
#app>.nav>.brand, #quitBtn {display:none!important}
#app>.nav>.chrome {display:flex!important;align-items:center!important;flex:none!important;gap:7px!important;padding:0!important;height:100%!important;background:none!important;border:0!important;app-region:drag;-webkit-app-region:drag;user-select:none}
#app>.nav>.chrome strong {white-space:nowrap;font-size:12px}
#app>.nav>.chrome .prototype-mark {white-space:nowrap;font-size:11px;margin:0 3px;color:#596f63}
#app>.nav .navtabs, #app>.nav .toolbar, #windowCommands, #windowCommands button {app-region:no-drag;-webkit-app-region:no-drag}
#app>.nav .toolbar {margin-left:auto}
#windowCommands {position:fixed;top:0;right:0;z-index:400;height:43px;display:flex;background:#f9fbf9;align-items:stretch}
#windowCommands button {display:grid;place-items:center;color:#365043;background:transparent;border:0;border-radius:0;width:42px;padding:0;cursor:default}
#windowCommands button:hover {background:#e4ece7}
#windowCommands button:focus-visible {outline:2px solid #33765a;outline-offset:-3px}
#windowCommands .window-close:hover {background:#b93d37;color:#fff}
#windowCommands svg {width:13px;height:13px;fill:none;stroke:currentColor;stroke-width:1.25;pointer-events:none}
@media(max-width:1010px){
 #app>.nav {display:grid!important;grid-template-columns:auto minmax(0,1fr);grid-template-rows:40px 34px;align-content:start;gap:0 12px!important;height:75px!important;min-height:75px!important;padding:0 0 0 10px!important}
 #app>.nav>.chrome {grid-area:1/1}
 #app>.nav>.navtabs {grid-area:1/2;justify-self:start;margin-right:126px}
 #app>.nav>.toolbar {grid-area:2/1/3/3;justify-self:stretch;margin:0;padding:0 9px 0 0;justify-content:flex-end;border-top:1px solid #e4eae5}
 #windowCommands {height:39px}
}
@media(max-width:680px){
 #app>.nav {gap:0 5px!important;padding-left:7px!important}
 #app>.nav>.chrome {gap:4px!important}
 #app>.nav>.chrome strong {font-size:11px}
 #app>.nav>.chrome .sub {display:none}
 #app>.nav>.chrome .prototype-mark {font-size:10px}
 #app>.nav>.navtabs {margin-right:104px}
 #windowCommands button {width:34px}
}
@media(max-width:490px){
 #app>.nav {grid-template-columns:minmax(0,1fr);grid-template-rows:34px 32px 30px;height:97px!important;min-height:97px!important}
 #app>.nav>.chrome {grid-area:1/1;padding-right:104px!important}
 #app>.nav>.navtabs {grid-area:2/1;margin:0;height:32px}
 #app>.nav>.toolbar {grid-area:3/1;margin:0}
 #windowCommands {height:33px}
}`;
    document.head.appendChild(style);
    bar.prepend(title);
    const modeLabel=title.querySelector('.prototype-mark');
    const showMode=()=>{
      if(modeLabel?.textContent==='Windows 环境'){modeLabel.textContent='本机';modeLabel.title='当前显示真实 Windows 环境';}
    };
    if(modeLabel){showMode();new MutationObserver(showMode).observe(modeLabel,{childList:true,characterData:true,subtree:true});}
    const commands=document.createElement('div');
    commands.id='windowCommands';commands.setAttribute('role','group');commands.setAttribute('aria-label','窗口控制');
    const icon=d=>'<svg viewBox="0 0 16 16" aria-hidden="true"><path d="'+d+'"/></svg>';
    const definitions=[['minimize','最小化','M2 8.5h12'],['maximize','最大化','M3 3h10v10H3z'],['close','关闭窗口','M3 3l10 10M13 3L3 13']];
    definitions.forEach(([key,label,d])=>{const b=document.createElement('button');b.type='button';b.dataset.command=key;b.className='window-'+key;b.title=label;b.setAttribute('aria-label',label);b.innerHTML=icon(d);b.addEventListener('click',()=>window.chrome.webview.postMessage('caption:'+key));commands.appendChild(b);});
    document.body.appendChild(commands);
    const sync=max=>{const b=commands.querySelector('.window-maximize');b.title=max?'还原窗口':'最大化';b.setAttribute('aria-label',b.title);b.innerHTML=icon(max?'M5 3h8v8M3 5h8v8H3z':'M3 3h10v10H3z');};
    window.chrome.webview.addEventListener('message',e=>{if(e.data==='caption:normal'||e.data==='caption:maximized')sync(e.data==='caption:maximized');});
    window.chrome.webview.postMessage('caption:ready');
    window.dispatchEvent(new Event('resize'));
  };
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',mount,{once:true});else mount();
})();
