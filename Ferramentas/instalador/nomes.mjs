// Nomes das cartas em portugues, para o instalador dizer qual arte acabou de chegar. Uso: node nomes.mjs
import { DatabaseSync } from 'node:sqlite'; import fs from 'node:fs'; import zlib from 'node:zlib';
const banco = new DatabaseSync('D:/Games/OmniDeck/build/Data/locales/pt-PT/cards.cdb', { readOnly: true });
const linhas = banco.prepare('select id, name from texts order by id').all().map(l => `${l.id}\t${String(l.name).replace(/[\t\r\n]/g, ' ')}`);
fs.writeFileSync('D:/Games/OmniDeck/tools/instalador/Instalador/nomes.gz', zlib.gzipSync(linhas.join('\n'), { level: 9 }));
console.log(linhas.length, 'nomes');
