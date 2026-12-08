'use strict';
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {JSDOM}=require('jsdom');
const root=path.join(__dirname,'..');
const html=fs.readFileSync(path.join(root,'index.html'),'utf8');
const desktop=fs.readFileSync(path.join(root,'../packaging_v3/desktop/desktop-chrome.js'),'utf8');
const dom=new JSDOM(html,{runScripts:'outside-only'}),w=dom.window,doc=w.document;
const sent=[],listeners={};
try{
 assert(doc.querySelector('#app > .chrome'));assert(!doc.querySelector('#windowCommands'));
 const before=doc.querySelector('.prototype-mark'),tab=doc.querySelector('[data-view="history"]');
 w.chrome={webview:{postMessage:m=>sent.push(m),addEventListener:(event,fn)=>listeners[event]=fn}};
 w.eval(desktop);doc.dispatchEvent(new w.Event('DOMContentLoaded'));w.eval(desktop);doc.dispatchEvent(new w.Event('DOMContentLoaded'));
 assert.equal(doc.querySelectorAll('#windowCommands').length,1);assert.equal(doc.querySelectorAll('.chrome').length,1);
 assert.equal(doc.querySelector('.nav > .chrome .prototype-mark'),before);assert.equal(doc.querySelector('[data-view="history"]'),tab);
 assert.equal(doc.querySelector('#app > .chrome'),null);
 const b=doc.querySelector('.window-maximize');listeners.message({data:'caption:maximized'});assert.equal(b.getAttribute('aria-label'),'还原窗口');listeners.message({data:'caption:normal'});assert.equal(b.title,'最大化');
 for(const button of doc.querySelectorAll('#windowCommands button')){assert(button.getAttribute('aria-label'));button.click();}
 assert.deepEqual(sent,['caption:ready','caption:minimize','caption:maximize','caption:close']);
 console.log('PASS desktop-only single toolbar, original status/control identity, accessible window commands and restore state');
}finally{w.close();}
