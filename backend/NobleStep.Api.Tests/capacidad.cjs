const fs=require('node:fs'); const os=require('node:os'); const {performance}=require('node:perf_hooks');
(async()=>{
 const base=process.env.NOBLESTEP_CAPACITY_API;
 const login=await fetch(base+'/auth/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({nombreUsuario:'admin',contrasena:'admin123'})});
 if(!login.ok) throw Error('Login HTTP '+login.status); const {token}=await login.json();
 const samples=[]; const start=performance.now();
 await Promise.all(Array.from({length:20},async(_,user)=>{
  for(let i=0;i<40;i++){
   const route=i%3===0?'/shop/products?pageNumber=1&pageSize=20':i%3===1?'/shop/products/'+(1+(i%20)):'/admin/ecommerce-orders?pageNumber=1&pageSize=20';
   const t=performance.now(); let status=0;
   try { const r=await fetch(base+route,{headers:{Authorization:'Bearer '+token,'X-Forwarded-For':'192.0.2.'+(user+1)},signal:AbortSignal.timeout(15000)}); status=r.status; await r.arrayBuffer(); } catch {}
   samples.push({route,status,ms:performance.now()-t});
  }
 }));
 const writeSamples=[];
 const ids=process.env.NOBLESTEP_CAPACITY_PRODUCTS.split(',').map(Number);
 await Promise.all(ids.map(async(id,user)=>{
  const t=performance.now();let status=0;
  try {const r=await fetch(base+'/inventory/adjustments',{method:'POST',headers:{'Content-Type':'application/json',Authorization:'Bearer '+token,'Idempotency-Key':require('node:crypto').randomUUID(),'X-Forwarded-For':'192.0.2.'+(user+1)},body:JSON.stringify({productoId:id,varianteId:50000+id,existenciaFisica:21,disponibleEsperado:20,motivo:'Conteo sintético de capacidad'}),signal:AbortSignal.timeout(15000)}); status=r.status;await r.arrayBuffer();}catch{}
  writeSamples.push({status,ms:performance.now()-t});
 }));
 const ws=writeSamples.map(x=>x.ms).sort((a,b)=>a-b);const p95Write=ws[Math.ceil(ws.length*.95)-1];
 const sorted=samples.map(x=>x.ms).sort((a,b)=>a-b); const p95=sorted[Math.ceil(sorted.length*.95)-1];
 const result={utc:new Date().toISOString(),scope:'Local disposable MySQL 8.4; not production certification',users:20,products:1030,orders:10000,requests:samples.length,durationMs:performance.now()-start,p95ReadMs:p95,errors:samples.filter(x=>x.status!==200).length,statuses:samples.reduce((a,x)=>(a[x.status]=(a[x.status]||0)+1,a),{}),readTargetMet:p95<1000,writes:{count:writeSamples.length,p95Ms:p95Write,targetMet:p95Write<2000,errors:writeSamples.filter(x=>x.status!==200).length,samples:writeSamples},host:{platform:os.platform(),arch:os.arch(),cpus:os.cpus().length,memoryBytes:os.totalmem()},samples};
 fs.mkdirSync(process.env.NOBLESTEP_CAPACITY_OUT,{recursive:true});fs.writeFileSync(process.env.NOBLESTEP_CAPACITY_OUT+'/latest.json',JSON.stringify(result,null,2));console.log(JSON.stringify({...result,samples:undefined}));
 if(result.errors || result.writes.errors) process.exitCode=1;
})().catch(e=>{console.error(e);process.exitCode=1});
