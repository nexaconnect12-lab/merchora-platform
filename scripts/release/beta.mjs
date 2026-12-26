// Synthetic session rehearsal. Only finite choices, no identifiers or free text.
const journeys={
  seller:['consent','sign-in','private-store','draft','review','sign-out'],
  customer:['consent','sign-in','discover','test-order','tracking','sign-out']
};
const categories=['access','privacy','accuracy','usability','reliability'];
export function trial(role){
  if(!Object.hasOwn(journeys,role))throw Error('Unknown role');
  const steps=journeys[role];
  let index=0, withdrawn=false;
  const findings=new Map();
  const halted=()=>[...findings.keys()].some(k=>k.endsWith('-blocker'));
  return {
    next:()=>withdrawn?'withdrawn':halted()?'stop':steps[index]??'finished',
    step(value){
      if(withdrawn||halted()||index>=steps.length||value!==steps[index])throw Error('Unexpected step');
      index++;
    },
    report(category,severity){
      if(withdrawn||!index||!categories.includes(category)||!['minor','major','blocker'].includes(severity))
        throw Error('Invalid observation');
      if(category==='privacy'||category==='access')severity='blocker';
      const key=category+'-'+severity;
      findings.set(key,(findings.get(key)??0)+1);
    },
    withdraw(){withdrawn=true;findings.clear();index=0;},
    summary(){
      if(withdrawn||!index)return null;
      return {role,completed:index===steps.length,halt:halted(),
        counts:Object.fromEntries(findings)};
    }
  };
}
