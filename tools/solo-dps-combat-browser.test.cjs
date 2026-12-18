#!/usr/bin/env node
"use strict";
// Genuine browser acceptance. Local execution is intentionally deferred to the
// user-selected existing Actions browser job; pure tests are not browser proof.
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),os=require('node:os');
const {spawn}=require('node:child_process');
const {assertSoloDpsIdentity}=require("./solo-dps-browser-identity.cjs");
const {createBrowserClick}=require('./solo-dps-browser-click.cjs');
const {magePreviewReady}=require('./solo-dps-mage-preview-ready.cjs');
const {createRegionCapture,segmentOffsets}=require('./solo-dps-rogue-capture.cjs');
const {installObserver,canonical,ranks,rejectionCases,gateNames,assertRejectedReportState,frameScrollable,readCombatTalentDetails,captureExpandedCombatTalents,readCombatTalentCoverage,assertCombatTalentCoverage,captureCombatAllocation}=require('./solo-dps-combat-browser-support.cjs');
const {compareReports}=require('../WarcraftSim.Api/wwwroot/solo-dps-comparison.js');
const BASE=process.env.CP174_BASE_URL||'http://127.0.0.1:5142',origin=new URL(BASE);
assert.ok(origin.protocol==='http:'&&['localhost','127.0.0.1','[::1]'].includes(origin.hostname));
assert.ok(!origin.username&&!origin.password&&!origin.search&&!origin.hash);
const root=path.resolve(process.env.CP174_REPORT_DIR||path.join(os.tmpdir(),'cp174-full-reports','combat-solo-ui'));
fs.mkdirSync(root,{recursive:true});
// Never remove or overwrite earlier acceptance outputs, including failed runs.
const reportDir=fs.mkdtempSync(path.join(root,'browser-')),stamp=path.basename(reportDir);
const screenshotDir=path.resolve(process.env.CP174_SCREENSHOT_DIR||'/tmp/cp174-ui-captures');fs.mkdirSync(screenshotDir,{recursive:true});
const profile=fs.mkdtempSync(path.join(os.tmpdir(),'cp175-combat-browser-'));
const port=Number(process.env.CP175_COMBAT_CDP_PORT||19381);
const proc=spawn(process.env.CP174_CHROME||'/usr/bin/google-chrome',['--headless','--no-sandbox','--disable-gpu','--disable-dev-shm-usage',`--remote-debugging-port=${port}`,`--user-data-dir=${profile}`,'about:blank'],{stdio:'ignore',windowsHide:true});
const sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms));
let ws,id=0;const pending=new Map(),browserErrors=[],gates=[],coverage=[],reportFiles=[],inputs=[];
function command(method,params={}){return new Promise((resolve,reject)=>{const key=++id,timer=setTimeout(()=>{pending.delete(key);reject(Error('CDP timed out: '+method));},20000);pending.set(key,{resolve:value=>{clearTimeout(timer);resolve(value);},reject:error=>{clearTimeout(timer);reject(error);}});ws.send(JSON.stringify({id:key,method,params}));});}
async function evaluate(expression){const result=await command('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(result.exceptionDetails)throw Error('Browser exception: '+JSON.stringify(result.exceptionDetails));return result.result?.value;}
const text=selector=>evaluate(`document.querySelector(${JSON.stringify(selector)})?.textContent`);
const sequence=()=>evaluate('window.__combatSequence');
function mark(name,details={}){assert.equal(deadlineExpired,false,'Expired deadline cannot complete more gates');assert.ok(gateNames.includes(name),'Unknown gate '+name);assert.ok(!gates.some(x=>x.name===name),'Duplicate gate '+name);gates.push({name,...details});}
async function until(expression,timeout=40000){const start=Date.now();while(Date.now()-start<timeout){if(await evaluate(expression))return;await sleep(100);}throw Error('Timed out: '+expression+'; '+JSON.stringify(await evaluate("({status:document.querySelector('#status')?.textContent,stats:document.querySelector('#statStatus')?.textContent,compare:document.querySelector('#compareStatus')?.textContent})")));}
const trustedClick=createBrowserClick({evaluate,command});
async function click(selector,button='left'){await trustedClick(selector,button);inputs.push(await evaluate('window.__soloDpsClickCurrent'));}
async function keyPress(key,code,windowsVirtualKeyCode,modifiers=0){for(const type of ['keyDown','keyUp'])await command('Input.dispatchKeyEvent',{type,key,code,windowsVirtualKeyCode,modifiers});}
async function setInput(selector,value,blur=true){
 const target=await evaluate(`(()=>{const e=document.querySelector(${JSON.stringify(selector)});return {tag:e.tagName,index:e.tagName==='SELECT'?[...e.options].findIndex(x=>x.value===${JSON.stringify(String(value))}):-1};})()`);
 await click(selector);
 if(target.tag==='SELECT'){assert.ok(target.index>=0,'Missing native select option '+selector+' '+value);await keyPress('Home','Home',36);for(let i=0;i<target.index;i++)await keyPress('ArrowDown','ArrowDown',40);await keyPress('Enter','Enter',13);}
 else{await keyPress('a','KeyA',65,2);if(String(value))await command('Input.insertText',{text:String(value)});else await keyPress('Backspace','Backspace',8);if(blur)await keyPress('Tab','Tab',9);}
 const selected=await evaluate(`({value:document.querySelector(${JSON.stringify(selector)}).value,confirmation:document.querySelector('#presetDialog').open})`);
 if(!(selector==='#spec'&&selected.confirmation))assert.equal(selected.value,String(value),'Trusted input must reach '+selector);
}
async function setChecked(selector,value){const current=await evaluate(`document.querySelector(${JSON.stringify(selector)}).checked`);if(current!==value)await click(selector);}
async function chooseSpec(value){await setInput('#spec',value);if(await evaluate("document.querySelector('#presetDialog').open"))await click('#confirmPreset');}

async function assertIdentity(){
 const identity=await evaluate("({classKey:document.querySelector('#classKey').value,specialization:document.querySelector('#spec').value,classLabel:document.querySelector('#classKey').selectedOptions[0].textContent,race:document.querySelector('#race').selectedOptions[0].textContent,displayedTitle:document.querySelector('#characterTitle').textContent,subtitle:document.querySelector('#characterSubtitle').textContent})");
 assertSoloDpsIdentity(identity,{classKey:'rogue',specialization:'combat'});
}
async function downloaded(filename,selector,destination){
 const file=path.join(reportDir,filename);assert.equal(fs.existsSync(file),false,'Previous download must already be preserved');
 await click(selector);let data;
 for(let i=0;i<160;i++){if(fs.existsSync(file)&&!fs.readdirSync(reportDir).some(x=>x.endsWith('.crdownload'))){try{data=JSON.parse(fs.readFileSync(file,'utf8'));break;}catch{}}await sleep(100);}
 assert.ok(data,'Actual complete JSON download required: '+filename);const target=path.join(reportDir,destination);assert.equal(fs.existsSync(target),false,'Do not replace acceptance output');fs.renameSync(file,target);return {data,file:target};
}
const exportBuild=async name=>{
 // Foreign-class rollback can enable export before its queued sidebar preview
 // renders. Wait for that current render before sampling this footer button;
 // the shared helper still requires one correctly targeted native click.
 await until("document.querySelector('#status').dataset.buildState==='ready'&&document.querySelector('#statStatus').textContent==='Up to date'&&!document.querySelector('#presetDialog').open&&!document.querySelector('#exportBuild').disabled");
 return downloaded('warcraftsim-build.json','#exportBuild',name+'-build.json');
};
function fixture(name,data){const file=path.join(reportDir,name+'.json');assert.equal(fs.existsSync(file),false);fs.writeFileSync(file,JSON.stringify(data,null,2));return file;}
async function observeImport(input='#file',status='#status'){
 await evaluate(`(()=>{window.__importStatus=false;window.__importChanged=false;window.__importObserver?.disconnect();window.__importObserver=new MutationObserver(()=>window.__importStatus=true);window.__importObserver.observe(document.querySelector(${JSON.stringify(status)}),{childList:true,subtree:true,characterData:true});document.querySelector(${JSON.stringify(input)}).addEventListener('change',()=>window.__importChanged=true,{once:true});})()`);
}
async function selectFile(button,input,file){assert.ok(fs.existsSync(file));await click(button);const doc=await command('DOM.getDocument'),node=await command('DOM.querySelector',{nodeId:doc.root.nodeId,selector:input});await command('DOM.setFileInputFiles',{nodeId:node.nodeId,files:[path.resolve(file)]});}
async function importBuild(file){await observeImport();const after=await sequence();await selectFile('#importBuild','#file',file);await until("window.__importChanged&&window.__importStatus&&document.querySelector('#file').value===''&&document.querySelector('#status').textContent==='Build imported.'");await ready(after);await assertIdentity();assert.equal(await evaluate("document.querySelector('#race').value"),JSON.parse(fs.readFileSync(file,'utf8')).race,'Import restores the explicitly saved race, not the class default');}
async function presetReady(classKey,specialization,after){await until(`document.querySelector('#classKey').value===${JSON.stringify(classKey)}&&document.querySelector('#spec').value===${JSON.stringify(specialization)}&&document.querySelector('#status').dataset.buildState===${JSON.stringify(specialization==='combat'?'input-required':'ready')}&&window.__combatHttp.some(x=>x.sequence>${after}&&x.url===${JSON.stringify('/api/forever/talents/'+classKey+'/'+specialization+'/default-itemized')}&&x.status===200)`);}
async function holdResponse(url,prefix=false){await evaluate(`window.__combatHold={url:${JSON.stringify(url)},prefix:${prefix},armed:true,held:false,released:false}`);}
async function releaseResponse(label,key='__combatHold'){const expression='window['+JSON.stringify(key)+']',held=await evaluate(`({held:${expression}.held,sequence:${expression}.sequence,url:${expression}.url})`);assert.equal(held.held,true);await evaluate(`(async()=>{${expression}.release();await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));})()`);assert.equal(await evaluate(expression+'.released'),true);coverage.push({gate:'held-real-response',label,...held});}
const captureRegion=createRegionCapture({evaluate,command,receipts:coverage,save:(name,data)=>fs.writeFileSync(path.join(screenshotDir,name),Buffer.from(data,'base64'),{flag:'wx'})});
const capture=(label,selector)=>captureRegion('combat-'+stamp+'-'+label,selector);
async function viewport(width,height,mobile){await command('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile});}
async function readable(selector){const layout=await evaluate(`(()=>{const elements=[...document.querySelectorAll(${JSON.stringify(selector)})].filter(x=>x.getClientRects().length);return {viewport:document.documentElement.clientWidth,width:document.documentElement.scrollWidth,rows:elements.map(x=>{const r=x.getBoundingClientRect();return {text:x.textContent,left:r.left,right:r.right,width:x.clientWidth,scrollWidth:x.scrollWidth,height:x.clientHeight,scrollHeight:x.scrollHeight};})};})()`);assert.ok(layout.rows.length);assert.ok(layout.width<=layout.viewport+1,'No horizontal document overflow');for(const r of layout.rows){assert.ok(r.left>=-1&&r.right<=layout.viewport+1,'Visible text stays within viewport '+r.text);assert.ok(r.scrollWidth<=r.width+1&&r.scrollHeight<=r.height+1,'Text not clipped '+r.text);}coverage.push({gate:'readable-layout',selector,...layout});}
async function importReport(slot,file){await observeImport('#compareFile','#compareStatus');await selectFile('#compareImport'+slot,'#compareFile',file);await until("window.__importChanged&&window.__importStatus&&document.querySelector('#compareFile').value===''");}
async function compare(a,b,label,compatible){await importReport('A',a.file);await importReport('B',b.file);const actual=compareReports(a.data,b.data);assert.equal(actual.comparable,compatible,actual.warnings.join('; '));assert.deepEqual(await evaluate('window.__combatComparisons.at(-1)'),actual,'Actual comparison renders complete captured report analysis');assert.match(await text('#compareStatus'),compatible?/Encounter settings match/:/Not directly comparable/);fixture(label+'-comparison',actual);return actual;}
const comparisonState=()=>evaluate("({labelA:document.querySelector('#compareLabelA').textContent,labelB:document.querySelector('#compareLabelB').textContent,hidden:document.querySelector('#compareDetails').hidden,rows:document.querySelector('#compareRows').innerHTML,warnings:document.querySelector('#compareWarnings').innerHTML,changes:document.querySelector('#compareChanges').innerHTML,useA:document.querySelector('#compareUseA').disabled,useB:document.querySelector('#compareUseB').disabled,lastComparison:window.__combatComparisons.at(-1)??null})");
async function rejectedReport(slot,file,label){
 const before=await comparisonState();await importReport(slot,file);
 const status=await text('#compareStatus'),after=await comparisonState();
 assertRejectedReportState(before,after,status,label);
 coverage.push({gate:'rejected-report-transaction',label,slot,status,before,after});
}
async function mobileIdentityFrame(){
 const fail=message=>{throw Error('Mobile identity capture: '+message);};
 const required=selector=>document.querySelector(selector)||fail('missing '+selector);
 const bounds=element=>{const r=element.getBoundingClientRect();return {left:r.left,top:r.top,right:r.right,bottom:r.bottom,width:r.width,height:r.height};};
 const visible=element=>element.getClientRects().length>0&&!['hidden','collapse'].includes(getComputedStyle(element).visibility);
 function snapshot(){
  if(!window.matchMedia('(max-width:790px)').matches)fail('requires the narrow responsive layout');
  const viewport={width:window.innerWidth,height:window.innerHeight},bar=required('.topbar'),card=required('.character-card');
  const header={...bounds(bar),position:getComputedStyle(bar).position};
  if(visible(card))fail('sidebar card must follow the source-defined narrow collapse');
  if(!visible(bar)||!['sticky','fixed'].includes(header.position)||header.left< -1||header.top< -1||header.right>viewport.width+1||header.bottom>viewport.height+1||header.width<=0||header.height<=0)fail('header is not fully visible in the native viewport');
  const inside=(r,owner)=>r.width>0&&r.height>0&&r.left>=owner.left-1&&r.right<=owner.right+1&&r.top>=owner.top-1&&r.bottom<=owner.bottom+1;
  const fields={};
  for(const id of ['classKey','spec','race','provisional']){
   const element=required('#'+id),label=element.closest('label'),r=bounds(element);
   if(!label||!visible(element)||!visible(label)||!inside(r,header)||!inside(bounds(label),header))fail('hidden or clipped identity control '+id);
   const hit=document.elementFromPoint((r.left+r.right)/2,(r.top+r.bottom)/2);
   if(hit!==element&&!element.contains(hit))fail('obscured identity control '+id);
   fields[id]={value:element.value,checked:element.checked,label:[...label.childNodes].filter(node=>node.nodeType===3).map(node=>node.textContent).join('').trim(),bounds:r,labelBounds:bounds(label)};
   if(element.tagName==='SELECT'){
    const selected=element.selectedOptions[0];if(!selected||!selected.textContent.trim())fail('missing selected identity label '+id);
    fields[id].selectedLabel=selected.textContent.trim();
   }
  }
  const levelElement=required('.level-chip'),level={text:required('.level-chip strong').textContent.trim(),bounds:bounds(levelElement)};
  if(!visible(levelElement)||!inside(level.bounds,header))fail('level indicator is hidden or clipped');
  return {viewport,header,cardHidden:true,fields,level};
 }
 let previous='',stable=0;
 for(let frame=0;frame<60;frame++){
  await new Promise(resolve=>requestAnimationFrame(resolve));const current=snapshot(),signature=JSON.stringify(current);
  stable=signature===previous?stable+1:0;previous=signature;if(stable>=2)return current;
 }
 fail('header identity did not settle');
}
async function captureIdentity(size){
 const narrow=await evaluate("window.matchMedia('(max-width:790px)').matches");
 if(!narrow){await capture('identity-stats-'+size,'.character-card,#stats,#statScope');return;}
 await assertIdentity();
 const measure=()=>evaluate('('+mobileIdentityFrame.toString()+')()'),frame=await measure();
 const owners=await evaluate("(()=>{const r=window.__combatCompleted.at(-1),p=window.__combatHttp.find(x=>x.sequence===window.__latestCombatPreview);return {build:{classKey:r.build.classKey,specialization:r.build.specialization,race:r.build.race,provisional:r.build.provisional},request:r.originalSimulationRequest.rogue.character,prepared:p.request.character,baselineRace:p.response.baseline.race,preparationSequence:p.sequence};})()");
 const identity={classKey:frame.fields.classKey.value,specialization:frame.fields.spec.value,race:frame.fields.race.value,provisional:frame.fields.provisional.checked};
 assert.deepEqual(identity,owners.build,'Visible header identity owns the completed report');
 for(const owner of [owners.request,owners.prepared]){assert.equal(owner.classKey,identity.classKey);assert.equal(owner.specializationKey,identity.specialization);assert.equal(owner.race,identity.race);assert.equal(owner.level,60);}
 assert.equal(owners.baselineRace,identity.race);assert.equal(frame.level.text,'60');assert.equal(identity.provisional,true);
 assert.deepEqual(Object.fromEntries(Object.entries(frame.fields).map(([id,field])=>[id,field.label])),{classKey:'Class',spec:'Build preset',race:'Race',provisional:'Historical baseline'});
 const shot=await command('Page.captureScreenshot',{format:'png',captureBeyondViewport:false}),bytes=Buffer.from(shot.data,'base64');
 assert.equal(bytes.subarray(0,8).toString('hex'),'89504e470d0a1a0a');assert.equal(bytes.readUInt32BE(16),frame.viewport.width);assert.equal(bytes.readUInt32BE(20),frame.viewport.height);
 assert.deepEqual(await measure(),frame,'Actual screenshot must preserve the measured visible header identity and geometry');
 const filename='combat-'+stamp+'-identity-header-'+size+'.png';fs.writeFileSync(path.join(screenshotDir,filename),bytes,{flag:'wx'});
 coverage.push({gate:'mobile-identity-coverage',filename,...frame,owners,screenshotWidth:bytes.readUInt32BE(16),screenshotHeight:bytes.readUInt32BE(20)});
 await capture('identity-stats-'+size,'#stats,#statScope');
}
const draftExpression="({controls:[...document.querySelectorAll('input:not([type=file]),select,textarea')].filter(x=>!['reportEventFilter'].includes(x.id)).map(x=>({id:x.id,value:x.value,checked:x.checked})),talents:[...document.querySelectorAll('[data-talent-key]')].map(x=>({key:x.dataset.talentKey,rank:x.querySelector('.talent-rank')?.textContent})),identity:[document.querySelector('#characterTitle').textContent,document.querySelector('#characterSubtitle').textContent],scope:[document.querySelector('#rogueSettingsTitle').textContent,document.querySelector('#rogueCombatScope').hidden,document.querySelector('#rogueAssassinationScope').hidden]})";
const paintExpression="({stats:document.querySelector('#stats').innerHTML,scope:document.querySelector('#statScope').textContent,statStatus:document.querySelector('#statStatus').textContent,status:document.querySelector('#status').textContent,priority:document.querySelector('#rogueRotationEntries').textContent})";
async function assertBlockedEditable(){
 const state=await evaluate("({blocked:['run','save','exportBuild'].map(id=>document.getElementById(id).disabled),editable:['classKey','spec','race','provisional','rogueStartingEnergyPercent','rogueMainHandWeaponDamage','seed'].map(id=>!document.getElementById(id).disabled&&!document.getElementById(id).closest('[inert]')),stats:document.querySelector('#stats').textContent,priority:document.querySelector('#rogueRotationEntries').textContent})");
 assert.ok(state.blocked.every(Boolean),'Unprepared build cannot run/save/export '+JSON.stringify(state));assert.ok(state.editable.every(Boolean),'Invalid inputs remain recoverable '+JSON.stringify(state));assert.equal(state.stats.trim(),'','No stale prepared stats');assert.ok(!state.priority.trim().startsWith('[')&&!state.priority.includes('abilityKey'),'No stale configured priority');
}
async function ready(after,fields={}){
 await until(`(()=>{const r=window.__combatHttp.find(x=>x.sequence===window.__latestCombatPreview);return r&&r.sequence>${after}&&r.status===200&&r.deliveredAt!==undefined&&document.querySelector('#classKey').value==='rogue'&&document.querySelector('#spec').value==='combat'&&document.querySelector('#status').dataset.buildState==='ready'&&['run','save','exportBuild'].every(id=>!document.getElementById(id).disabled)&&document.querySelector('#statStatus').textContent==='Up to date'&&r.request.character.race===document.querySelector('#race').value;})()`);
 const receipt=await evaluate('window.__combatHttp.find(x=>x.sequence===window.__latestCombatPreview)');await assertIdentity();
 assert.equal(receipt.response.baseline.race,receipt.request.character.race);assert.equal(Object.hasOwn(receipt.response,'request'),false,'Flat preview is not an echoed request receipt');assert.equal(Object.hasOwn(receipt.response,'preview'),false);
 for(const [key,value]of Object.entries({mainHandWeaponType:'sword',offHandWeaponType:'sword',bothWeaponsDaggers:false,additionalTargets:0,enableBossAttacks:false,useUtilityAbilities:false}))assert.equal(receipt.request[key],value,key);
 const controls=await evaluate("[...document.querySelectorAll('#rogueSettings input,#rogueSettings select')].map(x=>({id:x.id,type:x.type,value:x.value,checked:x.checked}))");
 for(const c of controls){const key=c.id.slice(5,6).toLowerCase()+c.id.slice(6),expected=receipt.request[key]??receipt.request.tuning?.[key];assert.notEqual(expected,undefined,'Every native setting must be bound '+c.id);assert.equal(c.type==='checkbox'?c.checked:c.type==='number'?Number(c.value):c.value,expected,'Exact current preview binding '+c.id);}
 const encounter=await evaluate("({seed:Number(document.querySelector('#seed').value),durationSeconds:Number(document.querySelector('#duration').value),targetMaximumHealth:Number(document.querySelector('#targetHealth').value),captureTimeline:document.querySelector('#timeline').checked})");for(const [key,value]of Object.entries(encounter))assert.equal(receipt.request[key],value,'Exact current encounter '+key);
 const selected=await evaluate("[...document.querySelectorAll('#talents [data-talent-key]')].map(x=>[x.dataset.talentKey,Number(x.querySelector('.talent-rank').textContent.split('/')[0])])");assert.equal(selected.length,11);for(const [key,value]of selected)assert.equal(receipt.request.talents.ranks[key]??0,value,'Exact current talent '+key);
 for(const [key,value]of Object.entries(fields))assert.equal(receipt.request[key]??receipt.request.tuning?.[key],value,key);
 const p=receipt.response,rendered=await evaluate("[...document.querySelectorAll('#stats > div')].map(x=>[x.querySelector('span')?.textContent.toLowerCase(),x.querySelector('strong')?.textContent])");
 for(const [key,value]of Object.entries(p.effectiveStats.values||p.effectiveStats)){const label=key==='energy'?'maximum energy':key==='health'?'maximum player health':key.replaceAll('-',' ');assert.ok(rendered.some(([name,text])=>name===label&&text===Number(value).toLocaleString('en-US',{minimumFractionDigits:key.includes('percent')?1:0,maximumFractionDigits:key.includes('percent')?1:2})),'Exact prepared stat '+key);}
 assert.ok(rendered.some(([key,value])=>key==='starting energy'&&value===Number(p.startingEnergy).toLocaleString('en-US',{maximumFractionDigits:2})));
 assert.deepEqual(JSON.parse(await text('#rogueRotationEntries')),p.rotation.entries,'Configured priority bound to exact flat preview');return receipt;
}
async function change(field,value){const selector='#rogue'+field[0].toUpperCase()+field.slice(1),current=await evaluate(`document.querySelector(${JSON.stringify(selector)}).${typeof value==='boolean'?'checked':'value'}`);assert.notEqual(String(current),String(value),'Fresh preview requires changed setting '+field);const after=await sequence();if(typeof value==='boolean')await click(selector);else await setInput(selector,value);return ready(after,{[field]:value});}
async function rejectedImport(file,label,{server=false}={}){
 const prior=await evaluate(draftExpression),before=await sequence(),priorReady=await evaluate("document.querySelector('#spec').value==='combat'&&!document.querySelector('#run').disabled"),priorReceipt=await evaluate('window.__combatHttp.find(x=>x.sequence===window.__latestCombatPreview)??null');
 await observeImport();await selectFile('#importBuild','#file',file);
 await until("window.__importChanged&&window.__importStatus&&document.querySelector('#file').value===''&&!/Build imported/.test(document.querySelector('#status').textContent)&&!document.querySelector('#importBuild').disabled");
 const message=await text('#status');assert.ok(message&&!/Class defaults loaded/.test(message),label+' explicit failure');
 if(server)assert.ok((await evaluate(`window.__combatHttp.filter(x=>x.sequence>${before}&&x.status===400&&(/validate-itemized|preview-rogue/.test(x.url)))`)).length>0,label+' genuine HTTP rejection');
 if(priorReady){const restored=await ready(priorReceipt.sequence-1);assert.deepEqual(restored.request,priorReceipt.request,label+' reacquired exact restored request');}
 else if(await evaluate("document.querySelector('#classKey').value==='rogue'&&document.querySelector('#spec').value==='combat'"))await assertBlockedEditable();
 assert.deepEqual(await evaluate(draftExpression),prior,label+' complete exact raw draft rollback');return message;
}
async function run(name,{lock=false,legacyBuild=null}={}){
 await click('[data-view=encounter]');const before=await sequence(),completed=await evaluate('window.__combatCompleted.length'),draft=await evaluate(draftExpression);
 if(lock)await holdResponse('/api/forever/character/simulate-level60');await click('#run');
 if(lock){await until('window.__combatHold.held');const controls=await evaluate("[...document.querySelectorAll('input,select,textarea,button')].map(x=>({id:x.id,disabled:x.disabled}))");assert.ok(controls.every(x=>x.disabled),'Pending run locks every control '+JSON.stringify(controls));const point=inputs.at(-1).point;for(let repeat=0;repeat<2;repeat++)for(const type of ['mousePressed','mouseReleased'])await command('Input.dispatchMouseEvent',{type,x:point.x,y:point.y,button:'left',clickCount:1});assert.equal(await evaluate(`window.__combatHttp.filter(x=>x.sequence>${before}&&x.url==='/api/forever/character/simulate-level60').length`),1);await releaseResponse('run-lock');}
 await until(`window.__combatCompleted.length>${completed}&&!document.querySelector('#run').disabled&&/Simulation completed/.test(document.querySelector('#status').textContent)`,60000);
 assert.deepEqual(await evaluate(draftExpression),draft,'Run preserves exact draft');const http=await evaluate(`window.__combatHttp.filter(x=>x.sequence>${before}&&x.url==='/api/forever/character/simulate-level60')`);assert.equal(http.length,1);assert.equal(http[0].status,200);
 const result=await downloaded('warcraftsim-simulation-report.json','#exportResults',name+'-report.json');reportFiles.push(path.basename(result.file));const report=result.data,raw=report.rawServerResponse,p=raw.preparation.preview,s=raw.sim,actor=s.run.summary.actorSummaries.rogue,r=report.originalSimulationRequest.rogue;
 assert.deepEqual(report,await evaluate('window.__combatCompleted.at(-1)'));assert.deepEqual(raw,http[0].response,'Complete raw response unchanged');assert.deepEqual(report.originalSimulationRequest,http[0].request);assert.deepEqual(report.combatPreparation,raw.preparation);assert.deepEqual(report.resolvedCharacter,p);assert.deepEqual(report.baselineProvenance,raw.baseline);assert.deepEqual(report.inputTiming,raw.inputTiming);assert.deepEqual(report.combatSummary.inputTiming,raw.inputTiming);assert.deepEqual(report.combatSummary.configuredRotation,p.rotation);assert.equal(report.combatSummary.attackPower,p.attackPower);assert.deepEqual(raw.preparation.request,r);
 assert.equal(raw.specialization,'combat');assert.equal(raw.talentSourceCommit,'1cc5ae1e9abdbf941b7326d2d90421822dce31ba');assert.ok(report.capabilityNotes.length);assert.deepEqual(r.talents.ranks,report.originalSimulationRequest.itemizedTalentRanks);assert.deepEqual(r.talents.ranks,report.build.talents.ranks);
 if(legacyBuild){
  assert.deepEqual(report.build,legacyBuild,'The genuine older saved build remains unchanged in a new report');
  assert.equal(Object.hasOwn(legacyBuild.encounter.rogue.tuning,'classWideMutilateBonusDamagePerHand'),false);
  assert.deepEqual(r.tuning,{...legacyBuild.encounter.rogue.tuning,classWideMutilateBonusDamagePerHand:null},'Only the current outgoing wire copy adds the inactive null');
 }else assert.deepEqual(r.tuning,report.build.encounter.rogue.tuning);
 const total=Object.values(r.talents.ranks).reduce((a,b)=>a+b,0);assert.equal(report.talentAllocation.totalSelectedRanks,total);assert.equal(report.talentAllocation.unspentPoints,51-total);assert.equal(raw.allocatedTalentPoints,total);assert.equal(raw.unspentTalentPoints,51-total);
 for(const selected of report.talentAllocation.selected){assert.ok(selected.simulationStatus);assert.ok(Object.hasOwn(selected,'dataConfidence'));assert.equal(selected.dataConfidence,null);assert.equal(typeof selected.knownLimitations,'string');assert.ok(selected.knownLimitations.trim());assert.equal(selected.historicalValidationSourceCommit,raw.talentSourceCommit);assert.equal(selected.rank,r.talents.ranks[selected.key]);assert.equal(selected.maxRank,ranks[selected.key]);}
 for(const key of ['maximumEnergy','maximumHealth'])assert.equal(p[key],s[key]);assert.equal(p.maximumEnergy,100);assert.equal(p.startingEnergy,actor.startingResources.energy);assert.equal(p.attackPower,p.effectiveStats.values['attack-power']);assert.equal(actor.damageTaken,0);
 for(const key of ['maximumEnergy','maximumHealth','endingEnergy','endingHealth','damageDone','dps'])assert.equal(report.combatSummary[key],s[key]);assert.equal(report.combatSummary.startingEnergy,p.startingEnergy);assert.equal(report.combatSummary.ownerDamage,s.damageDone);
 assert.deepEqual(report.combatSummary.targetSemantics,{level:63,mitigation:'physical-armor-nature-unmitigated',targetArmor:r.targetArmor,targetDodgePercent:r.targetDodgePercent,targetParryPercent:r.targetParryPercent,targetCount:1,initialHealthPercent:100});
 const cards=await evaluate("[...document.querySelectorAll('#metrics > div')].map(x=>[(x.querySelector('span')?.textContent||x.firstChild?.textContent||'').replace(/:\\s*$/,''),x.querySelector('strong')?.textContent])");
 for(const [key,value]of Object.entries({MaximumEnergy:p.maximumEnergy,StartingEnergy:p.startingEnergy,EndingEnergy:s.endingEnergy}))assert.deepEqual(cards.filter(([name])=>name===key),[[key,value.toLocaleString('en-US',{maximumFractionDigits:2})]],'Real resource card '+key);
 assert.deepEqual(await evaluate("[...document.querySelectorAll('#resultWarningList > div')].map(x=>x.textContent)"),[...new Set(report.warnings.filter(x=>typeof x==='string'&&x.trim()))]);assert.equal(compareReports(report,report).comparable,true);return result;
}
async function capturePriorityContents(size){
 const selector='#rogueRotationEntries',measure=top=>evaluate('('+frameScrollable.toString()+')('+JSON.stringify(selector)+','+JSON.stringify(top)+')');
 const before=await evaluate("({windowY:window.scrollY,scrollTop:document.querySelector('#rogueRotationEntries').scrollTop})"),initial=await measure(0),offsets=segmentOffsets(initial.total,initial.height,24),tiles=[];let covered=0;
 try{for(let index=0;index<offsets.length;index++){const actual=await measure(offsets[index]);assert.equal(actual.text,initial.text);assert.equal(actual.total,initial.total);assert.equal(actual.height,initial.height);assert.ok(actual.scrollTop<=covered+1,'Priority scroll cannot skip content');covered=Math.max(covered,actual.scrollTop+actual.height);const filename='combat-'+stamp+'-priority-content-'+size+'-'+(index+1)+'.png',shot=await command('Page.captureScreenshot',{format:'png',captureBeyondViewport:false});fs.writeFileSync(path.join(screenshotDir,filename),Buffer.from(shot.data,'base64'),{flag:'wx'});tiles.push({filename,...actual});}assert.ok(covered>=initial.total-1,'Every priority line captured');coverage.push({gate:'nested-priority-complete-coverage',size,tiles});}
 finally{await evaluate(`document.querySelector('#rogueRotationEntries').scrollTop=${before.scrollTop};window.scrollTo(0,${before.windowY})`);}
}
async function historicalBuildCompatibility(saved){
 const sourceFile=path.join(__dirname,'fixtures/rogue-legacy-compat/legacy-combat-build.json');
 const older=JSON.parse(fs.readFileSync(sourceFile,'utf8'));
 assert.equal(Object.hasOwn(older.encounter.rogue.tuning,'classWideMutilateBonusDamagePerHand'),false);
 await importBuild(sourceFile);assert.deepEqual((await exportBuild('historical-combat-roundtrip')).data,older);
 const executed=await run('historical-combat-current-engine',{legacyBuild:older});
 await importReport('A',executed.file);await importReport('B',executed.file);
 assert.match(await text('#compareStatus'),/Encounter settings match/);
 const rawReport=await downloaded('warcraftsim-simulation-report.json','#exportResults','historical-combat-after-report-import.json');
 assert.deepEqual(rawReport.data,executed.data,'Report import cannot rewrite completed results');
 const embedded=fixture('historical-combat-embedded-build',rawReport.data.build);
 await importBuild(embedded);assert.deepEqual((await exportBuild('historical-combat-embedded-roundtrip')).data,older);
 await click('[data-view=results]');const before=await sequence();await click('#replayResult');await until("/Deterministic Combat replay matched/.test(document.querySelector('#status').textContent)",60000);
 const replay=await evaluate(`window.__combatHttp.filter(x=>x.sequence>${before}&&x.url==='/api/forever/character/simulate-level60').at(-1)`);
 assert.equal(replay.status,200);assert.deepEqual(replay.request,executed.data.originalSimulationRequest);
 assert.equal(canonical(replay.response),canonical(executed.data.rawServerResponse),'Replay stays exact across the full CURRENT response');
 // These are synthetic admission probes made from a genuine current run, not
 // additional gameplay evidence. Modify every receipt copy coherently so the
 // rejection proves unsupported behavior is gated independently of equality.
 for(const [name,mutate] of [
  ['active-class-wide',r=>r.useClassWideTalents=true],
  ['nondefault-item-threshold',r=>r.combatItems.healthstoneBelowHealthPercent=74],
  ['active-tuning',r=>r.tuning.classWideMutilateBonusDamagePerHand=0]
 ]){
  const bad=structuredClone(executed.data);
  for(const request of [bad.originalSimulationRequest.rogue,bad.rawServerResponse.preparation.request,bad.combatPreparation.request])mutate(request);
  if(name==='active-tuning')bad.build.encounter.rogue.tuning.classWideMutilateBonusDamagePerHand=0;
  const file=fixture('historical-compat-rejected-'+name,bad);
  for(const slot of ['A','B'])await rejectedReport(slot,file,'historical-compat-'+name+'-'+slot);
 }
 coverage.push({gate:'historical-build-current-engine',fixture:'fixtures/rogue-legacy-compat/legacy-combat-build.json',savedBuildPreserved:true,report:path.basename(executed.file),reportReimported:true,embeddedBuildReimported:true,exactCurrentReplay:true,coherentRejections:6});
 await importBuild(saved.file);assert.deepEqual((await exportBuild('after-historical-combat')).data,saved.data);
}
async function captureAll(size){
 await captureIdentity(size);await click('[data-view=encounter]');await readable('#rogueSettings p,#rogueSettings label');await capture('scope-'+size,'#rogueSettingsTitle,#rogueCombatScope');await capture('controls-'+size,'#rogueSettings .settings-grid');
 await click('[data-view=talents]');await readable('#talentSummary,#talentCoverage,#rogueCombatTalentScope > p');
 const catalogReceipt=await captureCombatAllocation({read:()=>evaluate('('+readCombatTalentCoverage.toString()+')()'),capture,size,coverage});
 await captureExpandedCombatTalents({read:()=>evaluate('('+readCombatTalentDetails.toString()+')()'),click,capture,catalog:catalogReceipt.response.talents,size,coverage,catalogSequence:catalogReceipt.sequence});
 await capture('talents-'+size,'#talents');
 await click('[data-view=rotation]');await capture('priority-'+size,'#rogueFixedRotation');await capturePriorityContents(size);await click('[data-view=results]');await readable('#resultWarningList > div');await capture('resources-'+size,'#metrics');await capture('abilities-'+size,'#abilityCountNote,#abilities');await capture('warnings-'+size,'#resultWarnings');await capture('comparison-'+size,'.comparison-workspace');
}
async function main(){
 const began=Date.now();let tabs;for(let i=0;i<100;i++){try{tabs=await(await fetch(`http://127.0.0.1:${port}/json`)).json();if(tabs.some(x=>x.type==='page'))break;}catch{}await sleep(100);}assert.ok(tabs?.some(x=>x.type==='page'),'Chromium CDP unavailable');
 ws=new WebSocket(tabs.find(x=>x.type==='page').webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.addEventListener('open',resolve,{once:true});ws.addEventListener('error',reject,{once:true});});
 ws.addEventListener('message',event=>{const m=JSON.parse(event.data);if(m.id){const p=pending.get(m.id);pending.delete(m.id);if(p)m.error?p.reject(Error(m.error.message)):p.resolve(m.result);}else if(m.method==='Runtime.exceptionThrown')browserErrors.push(m.params.exceptionDetails);});
 for(const method of ['Page.enable','Runtime.enable','DOM.enable','Network.enable'])await command(method);
 await command('Network.emulateNetworkConditions',{offline:false,latency:Number(process.env.CP175_CDP_LATENCY_MS||100),downloadThroughput:-1,uploadThroughput:-1});
 await command('Page.addScriptToEvaluateOnNewDocument',{source:'('+installObserver.toString()+')()'});await command('Page.setDownloadBehavior',{behavior:'allow',downloadPath:reportDir});await command('Page.setInterceptFileChooserDialog',{enabled:true});await viewport(1440,1000,false);
 await command('Page.navigate',{url:BASE+'/solo-dps.html'});await until("document.querySelector('#status')?.dataset.buildState==='ready'&&/Class defaults loaded/.test(document.querySelector('#status').textContent)");
 await evaluate("(()=>{const original=window.WarcraftSimComparison.compareReports;window.__combatComparisons=[];window.WarcraftSimComparison.compareReports=(...args)=>{const result=original(...args);window.__combatComparisons.push(JSON.parse(JSON.stringify(result)));return result;};})()");
 let start=await sequence();await setInput('#classKey','rogue');await presetReady('rogue','assassination',start);assert.deepEqual(await evaluate("[...document.querySelector('#spec').options].map(x=>x.value)"),['assassination','combat','subtlety']);
 start=await sequence();await chooseSpec('combat');await presetReady('rogue','combat',start);await assertIdentity();assert.equal(await evaluate("document.querySelector('#provisional').checked"),false);await click('[data-view=encounter]');await assertBlockedEditable();
 await setInput('#race','human');await until("document.querySelector('#characterSubtitle').textContent==='Human · Level 60'&&!document.querySelector('#race').disabled");await assertBlockedEditable();start=await sequence();await setChecked('#provisional',true);const initialPreview=await ready(start);assert.equal(initialPreview.request.character.race,'human');assert.equal(initialPreview.response.maximumEnergy,100);assert.equal(initialPreview.response.maximumHealth,2273);assert.equal(initialPreview.response.attackPower,210);mark('flat-preparation-bound');
 for(const race of ['high-order-skyborne','windshaper-skyborne']){start=await sequence();await setInput('#race',race);await until(`window.__combatHttp.some(x=>x.sequence>${start}&&x.url.startsWith('/api/forever/character/base-stats?')&&x.url.includes('race=${race}')&&x.status===400&&x.deliveredAt!==undefined)`);await assertBlockedEditable();}
 start=await sequence();await setInput('#race','human');await ready(start);await setChecked('#provisional',false);await assertBlockedEditable();start=await sequence();await setChecked('#provisional',true);await ready(start);mark('unavailable-editable');
 const initial=await exportBuild('initial31');assert.deepEqual(initial.data.talents.ranks,ranks);assert.deepEqual([initial.data.talents.assassinationPointsSpent,initial.data.talents.combatPointsSpent,initial.data.talents.subtletyPointsSpent],[0,31,0]);
 // Native blank input, including whitespace sanitized by number inputs, is not
 // a genuine zero. The typed readers must block without trapping focus/inert.
 for(const [selector,zero]of [['#rogueTargetArmor',0],['#rogueStartingEnergyPercent',0],['#roguePoisonChargesPerWeapon',0],['#rogueMainHandWeaponDamage',0],['#seed',0]]){
  const original=await evaluate(`document.querySelector(${JSON.stringify(selector)}).value`);await setInput(selector,'',false);assert.equal(await evaluate('document.activeElement.id'),selector.slice(1));await assertBlockedEditable();start=await sequence();await setInput(selector,zero,false);await ready(start);start=await sequence();await setInput(selector,original);if(String(original)!==String(zero))await ready(start);
 }
 for(const selector of ['#duration','#targetHealth']){const original=await evaluate(`document.querySelector(${JSON.stringify(selector)}).value`);await setInput(selector,'',false);await assertBlockedEditable();start=await sequence();await setInput(selector,original);await ready(start);}mark('blank-versus-zero');
 for(const [field,value]of Object.entries({targetArmor:2100,targetDodgePercent:3,targetParryPercent:7,rogueMaximumHealth:4900,startingEnergyPercent:25,mainHandWeaponDamage:180,offHandWeaponDamage:130,mainHandSpeedSeconds:2.7,offHandSpeedSeconds:1.9,poisonChargesPerWeapon:80,mainHandPoison:'deadly',offHandPoison:'none',useExposeArmor:true}))await change(field,value);
 start=await sequence();await setInput('#duration',12);await ready(start);await setChecked('#timeline',true);await ready(start);mark('manual-controls');const saved=await exportBuild('manual31');
 await click('[data-view=talents]');assert.equal(await evaluate("document.querySelectorAll('#talents [data-talent-key]').length"),11);assertCombatTalentCoverage(await evaluate('('+readCombatTalentCoverage.toString()+')()'),31);assert.match(await text('#rogueCombatTalentLimitations'),/30\/60/);assert.match(await text('#rogueCombatTalentLimitations'),/10\/20/);
 start=await sequence();await click('[data-talent-key="adrenaline-rush"]','right');const without=await ready(start);assert.equal(Object.hasOwn(without.request.talents.ranks,'adrenaline-rush'),false,'Native removal retains the existing absent-key convention');assert.equal(without.request.talents.combatPointsSpent,30);const saved30=await exportBuild('manual30');assertCombatTalentCoverage(await evaluate('('+readCombatTalentCoverage.toString()+')()'),30);
 for(const key of ['precision','blade-flurry']){const prior=await evaluate(draftExpression),before=await sequence();await click('[data-talent-key="'+key+'"]','right');await until(`window.__combatHttp.some(x=>x.sequence>${before}&&x.url.endsWith('/validate-itemized')&&x.status===400&&x.deliveredAt!==undefined)`);await until("!document.querySelector('#run').disabled");assert.deepEqual(await evaluate(draftExpression),prior,'Illegal parent decrement restores every raw value '+key);}
 const cappedDraft=await evaluate(draftExpression),cappedSequence=await sequence();await click('[data-talent-key="precision"]');assert.deepEqual(await evaluate(draftExpression),cappedDraft,'Native rank cap cannot create Precision4');assert.equal(await evaluate(`window.__combatHttp.filter(x=>x.sequence>${cappedSequence}&&x.url.endsWith('/validate-itemized')).length`),0);
 await click('#clearTalents');await until("!document.querySelector('#run').disabled&&/0/.test(document.querySelector('#talentSummary').textContent)");const empty=await exportBuild('clear');assert.deepEqual(empty.data.talents.ranks,{});assert.equal(empty.data.talents.combatPointsSpent,0);assertCombatTalentCoverage(await evaluate('('+readCombatTalentCoverage.toString()+')()'),0);
 let before=await sequence();const emptyDraft=await evaluate(draftExpression);await click('[data-talent-key="adrenaline-rush"]');assert.match(await text('#status'),/^Talent locked:/,'Native locked-tier click is refused locally');assert.deepEqual(await evaluate(draftExpression),emptyDraft,'Illegal tier click is transactional');assert.equal(await evaluate(`window.__combatHttp.filter(x=>x.sequence>${before}&&x.url.endsWith('/validate-itemized')).length`),0,'Client tier rejection does not execute a candidate');mark('illegal-native-talents');
 start=await sequence();await click('[data-talent-key="improved-eviscerate"]');await ready(start);assert.equal((await exportBuild('early1')).data.talents.combatPointsSpent,1);assertCombatTalentCoverage(await evaluate('('+readCombatTalentCoverage.toString()+')()'),1);
 start=await sequence();await click('#resetTalents');await until(`window.__combatHttp.some(x=>x.sequence>${start}&&x.url==='/api/forever/talents/rogue/combat/default-itemized'&&x.status===200)&&!document.querySelector('#importBuild').disabled`);if(!await evaluate("document.querySelector('#provisional').checked"))await setChecked('#provisional',true);await ready(start);const reset=await exportBuild('reset31');assertCombatTalentCoverage(await evaluate('('+readCombatTalentCoverage.toString()+')()'),31);assert.deepEqual(reset.data.talents.ranks,ranks);assert.equal(reset.data.encounter.rogue.tuning.mainHandWeaponDamage,initial.data.encounter.rogue.tuning.mainHandWeaponDamage,'Restore preset also restores manual settings');mark('legal31-30-clear-reset');await importBuild(saved.file);
 await click('[data-view=rotation]');start=await sequence();await click('#roguePreviewRotation');await ready(start);assert.equal(await evaluate("window.__combatHttp.filter(x=>x.url==='/api/forever/rotation/preview'&&x.request?.specialization==='combat').length"),0);assert.equal(await evaluate("window.__combatHttp.filter(x=>x.url==='/api/forever/character/simulate-level60').length"),0);mark('preview-no-run');
 const a=await run('allocation31',{lock:true});mark('real-run-lock');mark('full-report-reconciliation');start=await sequence();await click('#replayResult');await until("/Deterministic Combat replay matched/.test(document.querySelector('#status').textContent)",60000);const replay=await evaluate(`window.__combatHttp.filter(x=>x.sequence>${start}&&x.url==='/api/forever/character/simulate-level60').at(-1)`);assert.equal(replay.status,200);assert.deepEqual(replay.request,a.data.originalSimulationRequest,'Replay submits the exact completed request');assert.equal(canonical(replay.response),canonical(a.data.rawServerResponse));assert.equal(await evaluate(`window.SoloDpsCombatIdentity.signature(${JSON.stringify(replay.response)})`),canonical(replay.response),'Production signature agrees with independent anchor-aware oracle');mark('complete-response-replay',{precision:'Every parsed JS value/field/order retained; exact Decimal token comparison is separate Python HTTP evidence.'});
 await importReport('A',a.file);const emptyB=await comparisonState();assert.equal(emptyB.labelB,'No report selected');assert.equal(emptyB.hidden,true);const missingPreparation=structuredClone(a.data);delete missingPreparation.combatPreparation;await rejectedReport('B',fixture('corrupt-empty-b-slot',missingPreparation),'empty-B-before-first-comparison');
 await importBuild(saved30.file);const b=await run('allocation30');await compare(a,b,'allocation31-vs30',true);const explicitZero=structuredClone(saved30.data);explicitZero.talents.ranks['adrenaline-rush']=0;const explicitZeroFile=fixture('explicit-zero-key-build',explicitZero);await importBuild(explicitZeroFile);assert.deepEqual((await exportBuild('explicit-zero-key-roundtrip')).data,explicitZero);const zeroReport=await run('allocation30-explicit-zero');await compare(b,zeroReport,'absent-vs-explicit-zero-key',true);assert.match(await text('#compareChanges'),/adrenaline|zero|presence/i);mark('matched31-30-comparison');await importBuild(saved.file);assert.deepEqual((await exportBuild('roundtrip')).data,saved.data);mark('build-roundtrip');
 await historicalBuildCompatibility(saved);
 const rejections=[];for(const {name,mutate}of rejectionCases){const bad=structuredClone(saved.data);mutate(bad);const file=fixture('rejected-'+name,bad);rejections.push({name,message:await rejectedImport(file,name)});assert.deepEqual((await exportBuild('restored-'+name)).data,saved.data);}mark('strict-import-rejections',{rejections});
 const bad=structuredClone(saved.data);bad.talents.ranks.precision=4;bad.talents.combatPointsSpent=32;const badFile=fixture('server-rejected-retry',bad);for(let attempt=0;attempt<2;attempt++)await rejectedImport(badFile,'same-file-'+attempt,{server:true});mark('same-file-retry');
 await click('[data-view=encounter]');await setInput('#rogueMainHandWeaponDamage','');await setInput('#seed',.5);await setInput('#rogueStartingEnergyPercent',101);await assertBlockedEditable();const localBad=structuredClone(saved.data);localBad.encounter.rogue.mainHandWeaponType='dagger';await rejectedImport(fixture('local-rejected-invalid-draft',localBad),'invalid-raw-local');await rejectedImport(badFile,'invalid-raw-server',{server:true});await assertBlockedEditable();await capture('failed-import-desktop','#rogueSettings');await viewport(390,844,true);await capture('failed-import-mobile','#rogueSettings');await viewport(1440,1000,false);mark('invalid-raw-rollback');await importBuild(saved.file);
 // Valid and invalid raw drafts remain exact through both directions of a
 // cross-specialization/class rejected import. No valid serializer is used as
 // an invalid-draft snapshot.
 for(const [classKey,spec]of [['rogue','assassination'],['mage','arcane']]){
  start=await sequence();if(classKey==='rogue')await chooseSpec(spec);else await setInput('#classKey',classKey);await presetReady(classKey,spec,start);await click('[data-view=encounter]');await setInput('#duration',13);const foreign=await exportBuild(classKey+'-valid-draft');await rejectedImport(badFile,classKey+'-valid-rollback',{server:true});assert.deepEqual((await exportBuild(classKey+'-valid-restored')).data,foreign.data);
  await setInput('#duration','');await rejectedImport(badFile,classKey+'-invalid-rollback',{server:true});await importBuild(saved.file);
  const invalidForeign=structuredClone(foreign.data);invalidForeign.talents.ranks['not-a-real-talent']=0;await rejectedImport(fixture(classKey+'-invalid-import',invalidForeign),'combat-origin-'+classKey);assert.deepEqual((await exportBuild(classKey+'-combat-restored')).data,saved.data);
 }
 mark('cross-identity-rollback');
 await click('[data-view=encounter]');await change('mainHandWeaponDamage',181);const dirty=await evaluate(draftExpression),dirtyBuild=await exportBuild('dirty');
 for(const action of ['cancel','escape']){await setInput('#spec','assassination');await until("document.querySelector('#presetDialog').open");if(action==='cancel')await click('#cancelPreset');else await keyPress('Escape','Escape',27);await until("!document.querySelector('#presetDialog').open");assert.deepEqual(await evaluate(draftExpression),dirty,'Dirty '+action+' preserves raw draft');}
 await click('#save');await change('mainHandWeaponDamage',182);start=await sequence();await click('#load');await ready(start,{mainHandWeaponDamage:181});assert.deepEqual((await exportBuild('load-saved')).data,dirtyBuild.data);mark('save-load');
 start=await sequence();await chooseSpec('assassination');await presetReady('rogue','assassination',start);const assassination=await exportBuild('confirmed-assassination');assert.equal(assassination.data.encounter.rogue.bothWeaponsDaggers,true);assert.equal(assassination.data.encounter.rogue.mainHandWeaponType,'dagger');assert.equal(assassination.data.talents.assassinationPointsSpent,38);await importBuild(saved.file);mark('dirty-cancel-escape-confirm');
 // Hold genuine HTTP responses after receipt, not synthesized events/bodies.
 await click('[data-view=encounter]');await holdResponse('/api/forever/character/preview-rogue');await setInput('#rogueMainHandWeaponDamage',191);await until('window.__combatHold.held');start=await sequence();await setInput('#rogueMainHandWeaponDamage',192,false);await ready(start);let paint=await evaluate(paintExpression);await releaseResponse('stale-success');assert.deepEqual(await evaluate(paintExpression),paint);mark('stale-success');
 await holdResponse('/api/forever/character/preview-rogue');await setInput('#roguePoisonChargesPerWeapon',2147483648);await until('window.__combatHold.held');assert.equal(await evaluate('window.__combatHttp.find(x=>x.sequence===window.__combatHold.sequence).status'),400,'Actual typed Int32 overflow rejection');start=await sequence();await setInput('#roguePoisonChargesPerWeapon',80);await ready(start);paint=await evaluate(paintExpression);await releaseResponse('stale-real-400');assert.deepEqual(await evaluate(paintExpression),paint);mark('stale-failure');
 await importBuild(saved.file);await click('[data-view=talents]');await holdResponse('/api/forever/talents/rogue/combat/validate-itemized');await click('[data-talent-key="adrenaline-rush"]','right');await until('window.__combatHold.held');start=await sequence();await chooseSpec('assassination');await presetReady('rogue','assassination',start);const beforeValidation=await exportBuild('before-late-validation');const releasedAfter=await sequence();await releaseResponse('late-validation');await until(`window.__combatHttp.some(x=>x.sequence>${releasedAfter}&&x.url==='/api/forever/talents/rogue/combat/validate'&&x.status===200&&x.deliveredAt!==undefined)`);await evaluate('new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)))');assert.deepEqual((await exportBuild('after-late-validation')).data,beforeValidation.data);mark('stale-validation');
 await holdResponse('/api/forever/talents/rogue/combat/default-itemized');await chooseSpec('combat');await until('window.__combatHold.held');start=await sequence();await setInput('#classKey','mage');await presetReady('mage','arcane',start);await until('('+magePreviewReady.toString()+')('+start+')');coverage.push({gate:'current-mage-preview-before-stale-release',...await evaluate('('+magePreviewReady.toString()+')('+start+')')});const beforePreset=await exportBuild('before-late-preset');await releaseResponse('late-combat-preset');assert.deepEqual((await exportBuild('after-late-preset')).data,beforePreset.data);mark('stale-preset');
 await importBuild(saved.file);await click('[data-view=encounter]');await holdResponse('/api/forever/character/preview-rogue');await setInput('#rogueMainHandWeaponDamage',193);await until('window.__combatHold.held');await setChecked('#provisional',false);await assertBlockedEditable();paint=await evaluate(paintExpression);await releaseResponse('late-baseline-opt-out');assert.deepEqual(await evaluate(paintExpression),paint);mark('stale-baseline');await importBuild(saved.file);
 await click('[data-view=encounter]');await change('mainHandWeaponDamage',200);const tuned=await run('weapon-choice');const valid=await compare(a,tuned,'weapon-choice',true);assert.notEqual(valid.dpsDelta,0);mark('tuning-choice-comparison');
 // No corruption is allowed to replace either validated A/B snapshot. Repaint
 // the OTHER slot first to expose a hidden assignment, then retry the same file.
 for(const [name,mutate]of [['missing-preparation',x=>delete x.combatPreparation],['missing-timing',x=>delete x.inputTiming],['wrong-energy',x=>x.combatSummary.maximumEnergy=101],['wrong-ranks',x=>x.rawServerResponse.preparation.request.talents.ranks.precision=2],['wrong-source',x=>x.talentAllocation.selected[0].historicalValidationSourceCommit='unverified'],['missing-limit',x=>delete x.talentAllocation.selected[0].knownLimitations]]){
  const corrupt=structuredClone(a.data);mutate(corrupt);const file=fixture('corrupted-'+name,corrupt);
  for(const slot of ['A','B']){await rejectedReport(slot,file,name+'-'+slot);await importReport(slot==='A'?'B':'A',slot==='A'?tuned.file:a.file);assert.deepEqual(await evaluate('window.__combatComparisons.at(-1)'),valid,'Rejected target slot remains unchanged after repaint');await rejectedReport(slot,file,name+'-'+slot+'-retry');}
 }
 mark('reject-before-slot-overwrite');
 await importBuild(saved.file);await click('[data-view=encounter]');start=await sequence();await setInput('#seed',142003);await ready(start);const seed=await run('different-seed');await compare(a,seed,'different-seed',false);assert.match(await text('#compareWarnings'),/seed/i);const rows=await evaluate("[...document.querySelectorAll('#compareRows tr')].map(x=>[...x.children].map(c=>c.textContent))");assert.equal(rows[0][3],'Not comparable');assert.equal(rows[1][3],'Not compared');
 await importBuild(saved.file);await click('[data-view=encounter]');await change('targetArmor',0);const armor=await run('different-target-armor');await compare(a,armor,'different-target-armor',false);assert.match(await text('#compareWarnings'),/armor|target|encounter/i);const armorRows=await evaluate("[...document.querySelectorAll('#compareRows tr')].map(x=>[...x.children].map(c=>c.textContent))");assert.equal(armorRows[0][3],'Not comparable');assert.equal(armorRows[1][3],'Not compared');await capture('incompatible-comparison-desktop','.comparison-workspace');await viewport(390,844,true);await capture('incompatible-comparison-mobile','.comparison-workspace');await viewport(1440,1000,false);mark('scenario-mismatch');
 // Internally coherent imports are consistency fixtures, never server attestations.
 for(const mode of ['timing','source']){const other=structuredClone(a.data);
  if(mode==='timing'){other.inputTiming.additionalInputLatencyMilliseconds=80;other.rawServerResponse.inputTiming.additionalInputLatencyMilliseconds=80;other.combatSummary.inputTiming.additionalInputLatencyMilliseconds=80;}
  else for(const baseline of [other.baselineProvenance,other.rawServerResponse.baseline,other.combatPreparation.preview.baseline,other.rawServerResponse.preparation.preview.baseline,other.resolvedCharacter.baseline])baseline.confidenceClassification='low-consistency-fixture';
  const file=fixture('coherent-mismatch-'+mode,other);await compare(a,{data:other,file},'coherent-mismatch-'+mode,false);assert.match(await text('#compareWarnings'),mode==='timing'?/timing|latency/i:/confidence|source|baseline/i);
 }
 mark('timing-source-mismatch');
 await importBuild(saved.file);await run('capture31');await compare(a,b,'capture-matched31-30',true);await captureAll('desktop');mark('desktop-coverage');await viewport(390,844,true);await captureAll('mobile');mark('mobile-coverage');
 const visibleAllocations=coverage.filter(receipt=>receipt.gate==='visible-combat-allocation');assert.deepEqual(visibleAllocations.map(receipt=>receipt.size),['desktop','mobile']);assert.ok(visibleAllocations.every(receipt=>receipt.allocated===31&&receipt.unspent===20),'Both viewport captures require the actual Combat allocation and selected-preset disclosure');
 const expandedDetails=coverage.filter(receipt=>receipt.gate==='expanded-combat-talent-details');assert.deepEqual(expandedDetails.map(receipt=>receipt.size),['desktop','mobile']);assert.ok(expandedDetails.every(receipt=>receipt.keys.length===11&&receipt.restoredClosed&&receipt.images>=11&&receipt.images<=176),'Both viewports require every expanded detail and native restoration');
 const historicalBuildCompatibilityReceipts=coverage.filter(x=>x.gate==='historical-build-current-engine');assert.equal(historicalBuildCompatibilityReceipts.length,1);
 assert.equal(deadlineExpired,false,'Expired browser deadline cannot publish a successful summary');assert.deepEqual(browserErrors,[]);assert.deepEqual(gates.map(x=>x.name).sort(),[...gateNames].sort());
 fs.writeFileSync(path.join(reportDir,'acceptance-summary.json'),JSON.stringify({status:'passed',sourceCommit:process.env.CP174_SOURCE_COMMIT||'unstamped-local',gates:gates.length,expectedGates:gateNames.length,historicalBuildCompatibility:historicalBuildCompatibilityReceipts,visibleAllocations,expandedTalentDetails:expandedDetails.map(({size,keys,images,elapsedMilliseconds,restoredClosed})=>({size,rows:keys.length,images,elapsedMilliseconds,restoredClosed})),reports:reportFiles,screenshotDir,stamp,elapsedSeconds:(Date.now()-began)/1000,normalization:'Complete parsed JSON envelope; anchor-aware nonzero generated GUID rename only; JS numbers, separate exact-Decimal HTTP gate; no fake successful completion events.'},null,2));console.log('Combat actual-browser acceptance passed: '+gates.length+' gates plus genuine older-build current-engine import/report/replay and 6 coherent A/B rejections. '+reportDir);
}
async function persist(error){
 const output={error:error?String(error):null,gates,coverage,inputs};
 // Persist known receipts immediately even if CDP becomes unresponsive during
 // later DOM/screenshot collection. Never lose completed gates on timeout.
 fs.writeFileSync(path.join(reportDir,error?'failure-receipts.json':'causal-gate-receipts.json'),JSON.stringify({...output,capturePending:true},null,2));
 try{Object.assign(output,{dom:await evaluate('document.body.innerText'),http:await evaluate('window.__combatHttp'),nativeInputs:await evaluate('window.__combatInputs'),completedReports:await evaluate('window.__combatCompleted'),comparisons:await evaluate('window.__combatComparisons'),buildState:await evaluate("({state:document.querySelector('#status').dataset.buildState,classKey:document.querySelector('#classKey').value,spec:document.querySelector('#spec').value,dialog:document.querySelector('#presetDialog').open})")});if(error){const shot=await command('Page.captureScreenshot',{format:'png',captureBeyondViewport:false});fs.writeFileSync(path.join(screenshotDir,'combat-'+stamp+'-failure.png'),Buffer.from(shot.data,'base64'),{flag:'wx'});}}catch(failure){output.captureFailure=String(failure);}
 fs.writeFileSync(path.join(reportDir,error?'failure-receipts.json':'causal-gate-receipts.json'),JSON.stringify(output,null,2));
}
// Finish causal receipts before the shell's300s backstop can terminate Node.
// The bounded deadline is failure, never a skipped gate or successful timeout.
let deadlineTimer,deadlineExpired=false;
const deadline=new Promise((_,reject)=>{deadlineTimer=setTimeout(()=>{deadlineExpired=true;reject(Error('Combat browser internal270s deadline; unfinished gates failed, causal evidence retained.'));},270000);});
Promise.race([main(),deadline]).then(()=>persist()).catch(async error=>{console.error(error);process.exitCode=1;const hardStop=setTimeout(()=>process.exit(1),15000);try{await persist(error);}finally{clearTimeout(hardStop);}}).finally(()=>{clearTimeout(deadlineTimer);try{ws?.close();}catch{}proc.kill();if(deadlineExpired)setTimeout(()=>process.exit(1),1000);});
