// Synthetic session rehearsal. Only finite choices, no identifiers or free text.
const journeys={
  seller:['consent','sign-in','private-store','draft','review','sign-out'],
  customer:['consent','sign-in','discover','test-order','tracking','sign-out']
};
const categories=['access','privacy','accuracy','usability','reliability'];
export function sequence(role){
  if(typeof role!=='string'||!Object.hasOwn(journeys,role))throw Error('Unknown role');
  return [...journeys[role]];
}
export function options(role){
  return [...sequence(role).slice(1),'none','prefer-not-to-answer'];
}
export function trial(role){
  const steps=sequence(role);
  let index=0, withdrawn=false,firstHelp=null,response=null;
  const findings=new Map();
  const halted=()=>[...findings.keys()].some(k=>k.endsWith('-blocker'));
  return {
    next:()=>withdrawn?'withdrawn':halted()?'stop':steps[index]??'finished',
    step(value){
      if(withdrawn||halted()||index>=steps.length||value!==steps[index])throw Error('Unexpected step');
      index++;
    },
    help(){
      if(withdrawn||halted()||!index||index>=steps.length)throw Error('No active task');
      firstHelp??=steps[index];
    },
    report(category,severity){
      if(withdrawn||halted()||!index||!categories.includes(category)||!['minor','major','blocker'].includes(severity))
        throw Error('Invalid observation');
      if(category==='privacy'||category==='access')severity='blocker';
      const key=category+'-'+severity;
      findings.set(key,(findings.get(key)??0)+1);
    },
    answer(choice){
      if(withdrawn||halted()||index!==steps.length||response!==null||!options(role).includes(choice))
        throw Error('Invalid debrief response');
      response=choice;
    },
    withdraw(){withdrawn=true;findings.clear();firstHelp=null;response=null;index=0;},
    debrief(){
      if(withdrawn||!index)return null;
      const issues=[...findings.keys()].map(key=>{
        const [category,severity]=key.split('-');
        return {category,severity,owner:category==='access'||category==='privacy'?'incident-review':role+'-team',
          retest:'pending'};
      });
      return {firstHelp,response,issues,next:halted()?'stop':index<steps.length?'continue':
        issues.some(i=>i.severity==='major')?'retest-before-next-cohort':'review'};
    },
    summary(){
      if(withdrawn||!index)return null;
      return {role,completed:index===steps.length,halt:halted(),
        counts:Object.fromEntries(findings)};
    }
  };
}
