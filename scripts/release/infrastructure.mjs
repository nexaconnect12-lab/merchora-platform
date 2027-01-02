import {meetsTargets} from './targets.mjs';
import {execFileSync} from 'node:child_process';
import {readFileSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {head,evidence,digest,hex,local} from './evidence.mjs';

export const checks=['privateIngress','identity','tenantIsolation','migration','rollback','restore','failover','alerts','mixedLoad'];
export const layers=['ingress','gateway','api','identity','database','privateMedia','backups','monitoring'];
export function qualifies(record,read){
  if(!record||record.environment!=='production'||!hex(record.topology)||!hex(record.objectives)||
    !hex(record.report)||record.approved!==true)return false;
  const bytes=read('production-report.json');
  const goals=read('objectives.json');
  const topology=read('topology.json');
  if(digest(bytes)!==record.report||digest(goals)!==record.objectives||
    digest(topology)!==record.topology)return false;
  const layout=JSON.parse(topology);
  if(layout.environment!=='production'||layout.artifact!==record.artifact||!hex(record.artifact)||
    !layers.every(k=>hex(layout.configurationDigests?.[k])))return false;
  const report=JSON.parse(bytes),limits=JSON.parse(goals);
  if(report.artifact!==record.artifact||report.topology!==record.topology||
    !checks.every(c=>report.checks?.[c]===true&&hex(report.evidenceDigests?.[c]))||report.errors!==0||report.unresolved!==0)return false;
  return meetsTargets(report,limits);
}

function desktop(){
  const docker=(...args)=>execFileSync('docker',['--context','desktop-linux',...args],{encoding:'utf8',windowsHide:true}).trim();
  if(docker('context','inspect','desktop-linux','--format','{{.Endpoints.docker.Host}}')!=='npipe:////./pipe/dockerDesktopLinuxEngine')
    throw Error('Expected local Docker Desktop named pipe');
  const images=['postgres:17-alpine','quay.io/keycloak/keycloak:26.4.7','mcr.microsoft.com/dotnet/aspnet:10.0',
    'caddy:2.11.9-alpine','minio/minio:RELEASE.2025-07-23T15-54-02Z','minio/mc:RELEASE.2025-07-21T05-28-08Z'];
  const ids=docker('image','inspect','--format','{{.Id}}',...images).split(/\r?\n/);
  if(ids.length!==images.length||ids.some(id=>!/^sha256:[0-9a-f]{64}$/.test(id)))throw Error('Missing local image');
  const [cpus,memoryBytes]=docker('info','--format','{{.NCPU}} {{.MemTotal}}').split(' ').map(Number);
  return {environment:'desktop-linux',cpus,memoryBytes,images:Object.fromEntries(images.map((s,i)=>[s,ids[i]]))};
}
if(process.argv[1]===fileURLToPath(import.meta.url)){
  const revision=head();
  const staging=desktop();
  const assessment=JSON.parse(local('internal.json'));
  const raw=readFileSync('.artifacts/operations/health.json');
  const health=JSON.parse(raw);
  const localVerified=assessment.revision===revision&&assessment.state==='passed'&&
    assessment.healthSha256===digest(raw).toUpperCase()&&health.success===true&&
    health.events.some(e=>e.state==='unready')&&health.events.at(-1)?.state==='healthy';
  const productionVerified=qualifies(evidence('production',revision),local);
  const result={revision,staging,localVerified,productionVerified,launch:'HOLD'};
  writeFileSync('.artifacts/security/infrastructure.json',JSON.stringify(result,null,2));
  console.log('Local assessment',localVerified,'Production evidence',productionVerified,'Launch HOLD');
  if(!localVerified)process.exitCode=1;
  else if(!productionVerified)process.exitCode=2;
}
