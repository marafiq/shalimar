const {createRequire}=require('node:module');
const fs=require('node:fs');
const zlib=require('node:zlib');
const path=require('node:path');
const repo='/workspace/shalimar-crm';
const {chromium}=createRequire(repo+'/samples/Shalimar.Crm/tests/package.json')('@playwright/test');
(async()=>{
 const manifest=JSON.parse(fs.readFileSync(repo+'/artifacts/crm/wwwroot/dist/.vite/manifest.json','utf8'));
 const features=['Contacts','Pipeline','Reports'];
 const assets=Object.fromEntries(features.map(name=>[name,manifest[`Client/views/${name}.tsx`].file]));
 const browser=await chromium.launch({headless:true});
 try {
  const context=await browser.newContext();const page=await context.newPage();
  const requests=[],errors=[];page.on('request',r=>requests.push(r.url()));page.on('pageerror',e=>errors.push(e.message));
  await page.goto('http://127.0.0.1:3000/',{waitUntil:'networkidle'});
  const initial=[...requests];
  for(const [name,file] of Object.entries(assets)) if(initial.some(url=>url.endsWith(file))) throw new Error('Initial Overview loaded '+name);
  await page.locator('a[href="/reports"]').first().click();
  await page.getByRole('heading',{name:'Reports & insights',exact:true}).waitFor();
  await page.waitForLoadState('networkidle');
  const navigation=requests.slice(initial.length);
  if(!navigation.some(url=>url.endsWith(assets.Reports))) throw new Error('Reports chunk not requested on navigation');
  for(const name of ['Contacts','Pipeline']) if(requests.some(url=>url.endsWith(assets[name]))) throw new Error('Unrelated feature fetched: '+name);
  if(errors.length)throw new Error(errors.join('\n'));
  const sizes={};
  for(const [name,file] of Object.entries({main:manifest['Client/main.tsx'].file,...assets})){
   const bytes=fs.readFileSync(path.join(repo,'artifacts/crm/wwwroot/dist',file));sizes[name]={file,bytes:bytes.length,gzipBytes:zlib.gzipSync(bytes).length};
  }
  console.log(JSON.stringify({result:'PASS',baseURL:'http://127.0.0.1:3000',initialRequests:initial,navigationRequests:navigation,pageErrors:errors,sizes},null,2));
  await context.close();
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exit(1)});
