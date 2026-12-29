// Artes internacionais como opcao de arte: um codigo nosso para cada, ligado ao da carta. Rodar depois de montar.mjs; repetir nao duplica nem muda codigos.
// Uso: node artes.mjs <ids.txt: um codigo de carta por linha> <pasta Data com locales> [cdb extra...]
import {DatabaseSync} from 'node:sqlite';import fs from 'fs';
const [,,ids,data,...extras]=process.argv;const lista=data+'/artes.txt';
const fixos=new Map(fs.existsSync(lista)?fs.readFileSync(lista,'utf8').split(/\r?\n/).map(l=>l.split(' ').map(Number)).filter(l=>l.length===2&&l[0]).map(([a,c])=>[c,a]):[]);
const usados=new Set(fixos.values());const bancos=fs.readdirSync(data+'/locales').map(l=>`${data}/locales/${l}/cards.cdb`).filter(f=>fs.existsSync(f));
const existe=new Map();for(const f of [...bancos,...extras]){const d=new DatabaseSync(f,{readOnly:true});for(const r of d.prepare('select id,alias from datas').all()){if(!usados.has(r.id))existe.set(r.id,r.alias)}d.close()}
if(fs.existsSync(data+'/codigos.txt'))for(const n of fs.readFileSync(data+'/codigos.txt','utf8').match(/\d{4,}/g))if(!existe.has(+n))existe.set(+n,0);
const novos=[];for(const id of fs.readFileSync(ids,'utf8').split(/\r?\n/).map(Number).filter(Boolean)){if(fixos.has(id))continue;if(!existe.has(id)){console.log('fora do banco',id);continue}
 // o motor aceita como a mesma carta ate 19 de distancia da carta comum
 const a=existe.get(id),base=a&&Math.abs(a-id)<20?a:id;let c=0;for(const s of [1,-1])for(let k=19;k>1&&!c;k--){if(k===10)continue;const t=base+s*k;if(t>0&&t<1e8&&!existe.has(t)&&!usados.has(t))c=t}
 if(!c){console.log('sem codigo livre',id);continue}usados.add(c);fixos.set(id,c);novos.push(id)}
for(const f of bancos){const d=new DatabaseSync(f);const cols=t=>d.prepare(`pragma table_info(${t})`).all().map(x=>x.name).filter(n=>n!=='id'&&n!=='alias').map(n=>`"${n}"`).join(',');const cd=cols('datas'),ct=cols('texts');
 const i=d.prepare(`insert or replace into datas(id,alias,${cd}) select ?,case when alias<>0 and abs(alias-id)<20 then alias else id end,${cd} from datas where id=?`),t=d.prepare(`insert or replace into texts(id,${ct}) select ?,${ct} from texts where id=?`);let n=0;d.exec('begin');for(const [id,c] of fixos){n+=Number(i.run(c,id).changes);t.run(c,id)}d.exec('commit');console.log(f.split('/').at(-2),n,'artes',d.prepare('pragma integrity_check').get().integrity_check);d.close()}
fs.writeFileSync(lista,[...fixos].map(([id,c])=>c+' '+id).join('\n')+'\n');console.log('novas',novos.length,'total',fixos.size);
