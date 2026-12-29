// Monta a atualizacao das cartas em uma pasta separada. Nao altera o jogo.
// Depois, rodar artes.mjs com o artes.txt atual em <saida>/Data: os codigos das artes nao podem mudar.
// Uso: node montar.mjs <novo: idiomas do mycard/ygopro-database> <en.json do YGOPRODeck> <konami.json: [cid,nome]> <Data do jogo> <scripts novos> <scripts atuais> <saida>
import {DatabaseSync} from 'node:sqlite';import fs from 'fs';import path from 'path';
const [,,novo,api,konami,jogo,repo,atuais,saida]=process.argv;const hoje=new Date().toISOString().slice(0,10);
fs.rmSync(saida,{recursive:true,force:true});
const en=JSON.parse(fs.readFileSync(api)).data,K=new Set(JSON.parse(fs.readFileSync(konami)).map(x=>x[0]));
const N=s=>s.toLowerCase().normalize('NFD').replace(/[^a-z0-9]/g,'');
const ler=f=>{const s=new DatabaseSync(f,{readOnly:true}).prepare('select t.id,t.name,d.alias,d.ot,d.type from texts t join datas d on d.id=t.id');return new Map(s.all().map(x=>[x.id,x]))};
const banco=ler(novo+'/en-US_mdpro3/cards.cdb');const perto=x=>x.alias&&Math.abs(x.alias-x.id)<20?x.alias:x.id;
// onde saiu: o banco vale, mais o que o site oficial em portugues ou a data do TCG ja mostram
const tcg=new Set();for(const c of en){const m=c.misc_info?.[0],x=banco.get(c.id);if(x&&!(x.ot&2)&&(K.has(m?.konami_id)||m?.tcg_date&&m.tcg_date<=hoje))tcg.add(perto(x))}
for(const l of fs.readdirSync(jogo+'/locales')){const de=novo+'/'+(l==='en-US'?'en-US_mdpro3':l),p=saida+'/Data/locales/'+l;fs.mkdirSync(p,{recursive:true});
 const tem=fs.existsSync(de+'/cards.cdb')&&fs.statSync(de+'/cards.cdb').size>1e6;fs.copyFileSync((tem?de:jogo+'/locales/'+l)+'/cards.cdb',p+'/cards.cdb');if(tem)fs.copyFileSync(de+'/strings.conf',p+'/strings.conf');
 const d=new DatabaseSync(p+'/cards.cdb');if(!tem){d.exec('pragma foreign_keys=off');d.exec(`attach '${(novo+'/zh-CN/cards.cdb').replace(/'/g,"''")}' as z`);for(const t of ['texts','datas'])d.exec(`insert into ${t} select * from z.${t} where id not in (select id from ${t})`)}
 const u=d.prepare('update datas set ot=ot|2 where id=? or (alias=? and abs(id-alias)<20)');let n=0;d.exec('begin');for(const id of tcg)n+=Number(u.run(id,id).changes);d.exec('commit');
 console.log(l,tem?'novo':'completado com zh-CN',d.prepare('select count(*) n from texts').get().n,'cartas; TCG marcado em',n,d.prepare('pragma integrity_check').get().integrity_check);d.close()}
// grupos de codigos da mesma carta
const porNome=new Map();for(const x of banco.values())if(!x.alias||!porNome.has(N(x.name)))porNome.set(N(x.name),x.id);
const linhas=[];for(const c of en){if(/Skill/.test(c.type))continue;const g=new Set([c.id]);const b=c.misc_info?.[0]?.beta_id;if(b)g.add(b);const n=porNome.get(N(c.name));if(n&&!banco.has(c.id))g.add(n);if(g.size>1)linhas.push([...g].join(' '))}
// mesma arte, codigo diferente na lista mundial (comparadas a olho)
for(const l of ['27847700 24094654','36996508 46986416','61307543 61307542']){const i=linhas.findIndex(x=>x.split(' ').includes(l.split(' ')[0]));if(i>=0)linhas.splice(i,1);linhas.push(l)}
fs.writeFileSync(saida+'/Data/codigos.txt','# Codigos da mesma carta: oficial, provisorio e de outros sites. Gerado por tools/cartas/montar.mjs\n'+linhas.join('\n')+'\n');console.log('grupos de codigos',linhas.length);
// scripts: so os que faltam, e a base de que eles dependem
fs.mkdirSync(saida+'/script',{recursive:true});const tem=new Set(fs.readdirSync(atuais));const idn=ler(saida+'/Data/locales/pt-PT/cards.cdb');let s=0;
for(const f of fs.readdirSync(repo))if(/^c\d+\.lua$/.test(f)&&!tem.has(f)&&idn.has(+f.slice(1,-4))){fs.copyFileSync(repo+'/'+f,saida+'/script/'+f);s++}
for(const f of ['constant.lua','procedure.lua','c8173184.lua'])fs.copyFileSync(repo+'/'+f,saida+'/script/'+f);console.log('scripts novos',s);
