"use strict";
const $ = id => document.getElementById(id);
const fmt = (n, digits=0) => n == null ? '—' : Number(n).toLocaleString('ru-RU',{maximumFractionDigits:digits});
const percent = (v,total) => total > 0 ? Math.min(100,Math.max(0,Math.round(Number(v||0)/total*100))) : 0;
const dateNow = () => {const d=new Date();return [d.getFullYear(),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0')].join('-')};
function bar(id,p){$(id).style.width=`${p}%`}
function renderChart(history){
 const svg=$('weight-chart');svg.replaceChildren();const NS='http://www.w3.org/2000/svg';
 const node=(tag,attrs,text)=>{const el=document.createElementNS(NS,tag);for(const [k,v] of Object.entries(attrs||{}))el.setAttribute(k,v);if(text!==undefined)el.textContent=text;svg.append(el);return el};
 const items=(history||[]).filter(x=>x.weightKg!=null);
 if(!items.length){node('text',{x:195,y:93,'text-anchor':'middle'},'Нет измерений веса');return}
 let vals=items.map(x=>Number(x.weightKg)),min=Math.min(...vals),max=Math.max(...vals),padding=Math.max(1,(max-min)*.25);min=Math.floor((min-padding)*2)/2;max=Math.ceil((max+padding)*2)/2;
 const x=i=>items.length===1?205:46+i*337/(items.length-1),y=v=>17+(max-v)/(max-min||1)*133;
 for(let i=0;i<4;i++){let v=max-(max-min)*i/3;let yy=17+133*i/3;node('line',{x1:42,y1:yy,x2:392,y2:yy,class:'gridline'});node('text',{x:36,y:yy+4,'text-anchor':'end'},fmt(v,1))}
 node('line',{x1:42,y1:150,x2:392,y2:150,class:'axis'});
 const pts=items.map((it,i)=>`${x(i)},${y(Number(it.weightKg))}`).join(' ');
 if(items.length>1){const first=x(0),last=x(items.length-1);node('polygon',{points:`${first},150 ${pts} ${last},150`,fill:'rgba(0,119,255,.23)',stroke:'none'});node('polyline',{points:pts,fill:'none',stroke:'#078fff','stroke-width':3.5,'stroke-linecap':'round','stroke-linejoin':'round'})}
 items.forEach((it,i)=>{node('circle',{cx:x(i),cy:y(Number(it.weightKg)),r:4.5,fill:'#eff8ff',stroke:'#078fff','stroke-width':2});if(items.length<=6||i===0||i===items.length-1||i%Math.ceil(items.length/5)===0){const d=new Date(`${it.date}T12:00:00`);node('text',{x:x(i),y:173,'text-anchor':'middle'},d.toLocaleDateString('ru-RU',{day:'numeric',month:'short'}))}})
}
function render(data){
 const work=data.todayWorkouts?.[0]||data.unfinishedWorkouts?.[0];
 $('workout-heading').textContent=work?.programName|| (data.isRestDay?'День отдыха':'Тренировка не запланирована');
 $('duration').textContent=work?`${fmt(work.durationMinutes)} мин`:'— мин';
 $('exercise-count').textContent=work?`${fmt(work.exerciseCount)} упражнений`:'— упражнений';
 $('workout-start').href=work?`/html/workout.html?workoutId=${encodeURIComponent(work.id)}`:'/html/training.html';
 $('workout-start').querySelector('span').textContent=work?.sessionStatus==='InProgress'?'Продолжить тренировку':work?'Начать тренировку':data.isRestDay?'Открыть календарь':'Мои тренировки';
 $('exercise-title').textContent=work?`Упражнения (${work.exerciseCount})`:'Тренировки';
 $('exercise-preview-items').replaceChildren();
 const info=document.createElement('p');info.className='muted';info.textContent=work?`В программе ${work.exerciseCount} упражнений. Откройте тренировку для просмотра списка.`:data.isRestDay?'Сегодня день восстановления.':'На сегодня нет назначенной тренировки.';$('exercise-preview-items').append(info);
 $('exercises-link').href=work?$('workout-start').href:'/html/training.html';
 const n=data.nutrition||{},cal=Number(n.eatenCalories||0),target=Number(n.targetCalories||0),p=percent(cal,target);
 $('calorie-eaten').textContent=fmt(cal);$('calorie-target').textContent=target?fmt(target):'—';$('calorie-percent').textContent=target?`${p}%`:'—';$('calorie-ring').style.setProperty('--percent',`${p}%`);bar('calorie-bar',p);
 const macros=[['proteins',n.proteins,n.proteinsTarget],['fats',n.fats,n.fatsTarget],['carbs',n.carbohydrates,n.carbohydratesTarget]];
 for(const [name,value,goal] of macros){$(name+'-value').textContent=goal>0?`${fmt(value,1)}/${fmt(goal,1)} г`:`${fmt(value,1)} г`;bar(name+'-bar',goal>0?percent(value,goal):0)}
 $('weight-value').textContent=fmt(data.latestWeight?.weightKg,1);
 const history=data.weightHistory||[];if(history.length>1){const diff=Number(history[history.length-1].weightKg)-Number(history[0].weightKg);const label=(diff>0?'+':'')+fmt(diff,1)+' кг за период';$('weight-change').textContent=(diff<0?'↘ ':diff>0?'↗ ':'→ ')+label;$('weight-change').style.color=diff<0?'#02e76c':diff>0?'#ffc440':'#9fb0bf'}else{$('weight-change').classList.add('unknown');$('weight-change').textContent=history.length?'Недостаточно данных для сравнения':'Нет истории измерений'}renderChart(history)
}
async function load(){const notice=$('notice');notice.hidden=false;notice.textContent='Загружаем данные…';try{const res=await fetch('/api/dashboard?date='+dateNow(),{credentials:'same-origin',headers:{Accept:'application/json'}});if(res.status===401||res.status===403){notice.innerHTML='Для просмотра персональных данных необходимо <a href="/html/login.html">войти в аккаунт</a>.';return}if(!res.ok)throw Error(`Ошибка загрузки: ${res.status}`);render(await res.json());notice.hidden=true}catch(e){notice.textContent=e.message||'Не удалось загрузить данные'}}
async function loadProfile(){try{const res=await fetch('/api/auth/me',{credentials:'same-origin'});if(!res.ok)return;const user=await res.json();const name=user.name||user.firstName||user.login||'спортсмен';$('greeting-name').textContent=String(name).split(' ')[0];$('account-name').innerHTML='';$('account-name').append(document.createTextNode(name+' '));const arrow=document.createElement('span');arrow.textContent='⌄';$('account-name').append(arrow)}catch{}}
load();loadProfile();
