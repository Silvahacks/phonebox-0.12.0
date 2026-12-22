import { api } from './main.js';

const el = (tag, css, text) => Object.assign(document.createElement(tag), { textContent: text || '', style: css });
const box = 'background:#1b1f27;color:#fff;border:1px solid #3a4150;border-radius:12px;padding:10px;font:16px system-ui;';
const open = el('button', box + 'position:fixed;right:12px;bottom:12px;z-index:9998;', 'IA');
const panel = el('div', 'position:fixed;inset:0;z-index:9999;background:#0f1115;display:none;flex-direction:column;padding:12px;gap:8px;');
const log = el('div', 'flex:1;overflow:auto;white-space:pre-wrap;color:#fff;font:16px system-ui;');
const row = el('div', 'display:flex;gap:6px;');
const who = el('select', box);
who.append(new Option('Google', 'google'), new Option('Nemotron', 'nvidia'));
const input = el('input', box + 'flex:1;min-width:0;');
input.placeholder = 'Pergunte à IA';
const send = el('button', box, '➤');
const close = el('button', box + 'align-self:flex-end;', '✕');
row.append(who, input, send);
panel.append(close, log, row);
document.body.append(open, panel);

open.onclick = () => { panel.style.display = 'flex'; };
close.onclick = () => { panel.style.display = 'none'; };
send.onclick = async () => {
  const q = input.value.trim();
  if (!q) return;
  input.value = '';
  log.append(el('p', 'opacity:.7;', q));
  const answer = el('p', '', '…');
  log.append(answer);
  try {
    const r = await api(`/api/ai/ask?p=${who.value}&q=${encodeURIComponent(q)}`, 'POST', 90000);
    answer.textContent = r.text;
  } catch (e) {
    answer.textContent = 'Sem resposta do PC (' + e.message + ')';
  }
  answer.scrollIntoView();
};
