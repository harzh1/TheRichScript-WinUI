// node summarize.cjs 90 ../../obj/navigation-baseline ../../obj/navigation-current
const fs = require('node:fs')
const path = require('node:path')
const [hz, ...dirs] = process.argv.slice(2)
if (!(Number(hz)>0) || !dirs.length) throw Error('Supply refresh Hz and one or more run directories')
const budget = 1000 / Number(hz)
const sum = a => a.reduce((acc, n) => acc+n,0)
const pct = (a,p) => a.slice().sort((a,b)=>a-b)[Math.ceil(a.length*p)-1]
const round = x => Math.round(x*10)/10
const mean = a => sum(a)/a.length
for(const dir of dirs){
  const runs = fs.readdirSync(dir).filter(x=>/^run-0-\d+\.json$/.test(x))
    .map(x=>JSON.parse(fs.readFileSync(path.join(dir,x))))
  if(!runs.length) throw Error('No samples in '+dir)
  const samples = runs.flatMap(run=>run.samples.map((s,i)=>{
    const first=s.frames.find(t=>t>=s.loaded)
    if(!run.animations || s.actual!==s.page+'Page' || s.loaded<0 || first===undefined)
      throw Error('Incomplete navigation: '+s.page)
    const passLength = new Set(run.samples.map(sample => sample.page)).size
    return {...s, first, phase:i<passLength?'first pass':i<2*passLength?'second pass':'short loops'}
  }))
  console.log(dir, 'runs',runs.length,'window',runs.map(r=>[round(r.width),round(r.height)]))
  const report={}
  for(const key of ['overall','first pass','second pass','short loops',...new Set(samples.map(s=>s.page))]){
    const rows=samples.filter(s=>key==='overall'||s.phase===key||s.page===key)
    const frames=rows.flatMap(r=>r.renderMs)
    report[key]={
      n:rows.length, loaded:round(pct(rows.map(r=>r.loaded),.5)),
      first:round(pct(rows.map(r=>r.first),.5)), firstP95:round(pct(rows.map(r=>r.first),.95)),
      longest:round(Math.max(...frames)), overBudget:frames.filter(t=>t>budget).length,
      over50:frames.filter(t=>t>50).length, slotsLost:sum(frames.map(t=>Math.max(0,Math.ceil(t/budget)-1))),
      cpuMs:round(mean(rows.map(r=>r.cpuMs))), allocKiB:round(mean(rows.map(r=>r.allocated))/1024),
      peakWsMiB:round(Math.max(...rows.map(r=>r.ws))/1048576)
    }
  }
  console.table(report)
}
