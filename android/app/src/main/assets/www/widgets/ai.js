import { API, PANEL_HEADERS, bridge, h, haptic } from '../main.js';
import { W } from '../registry.js';
import { dictationSessions } from './dictation-session.js';

W.ai = {
  needs: [],
  create(box, { w }) {
    const o = w.options || {};
    let session = 0, alive = true;
    const log = h('div');
    log.style.cssText = 'flex:1;min-height:0;overflow:auto;white-space:pre-wrap;user-select:text';
    const input = h('input');
    input.placeholder = 'Pergunte ou peça algo';
    input.style.cssText = 'flex:1;min-width:0;background:transparent;color:inherit;border:1px solid currentColor;border-radius:10px;padding:8px;font:inherit';
    const mic = h('button', 'pb main');
    mic.innerHTML = '<svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5 11a7 7 0 0 0 14 0M12 18v3"/></svg>';
    const go = h('button', 'pb', '➤');
    const bar = h('div', null, mic, input, go);
    bar.style.cssText = 'display:flex;gap:6px;align-items:center';
    const wrap = h('div', null, h('div', 'w-title', 'Assistente IA'), log, bar);
    wrap.style.cssText = 'display:flex;flex-direction:column;gap:6px;height:100%';
    box.append(wrap);

    async function ask(q, spoken) {
      if (!q.trim()) return;
      input.value = '';
      log.textContent = `Você: ${q}\n…`;
      try {
        const r = await fetch(`${API}/ai/ask?p=${o.provider || 'google'}&q=${encodeURIComponent(q)}`, {
          method: 'POST', cache: 'no-store', headers: { ...PANEL_HEADERS, 'X-PhoneBox-Timeout': '30000' } });
        if (!r.ok) throw new Error('HTTP ' + r.status);
        const { text } = await r.json();
        if (!alive) return;
        log.textContent = `Você: ${q}\n${text}`;
        if (spoken && o.speak !== false) bridge?.speakHaVoice?.(text.slice(0, 600), 'pt-BR');
      } catch (e) {
        log.textContent = `Sem resposta do PC (${e.message})`;
      }
    }

    function onSpeech(kind, text, id) {
      if (!alive || id !== session) return;
      if (kind === 'partial') input.value = text;
      else if (kind === 'final' || kind === 'error') {
        dictationSessions.delete(id);
        session = 0;
        mic.classList.remove('on');
        if (kind === 'final') ask(text, true);
        else log.textContent = 'Não ouvi: ' + text;
      }
    }

    go.onclick = () => { haptic(); ask(input.value, false); };
    input.onkeydown = (e) => { if (e.key === 'Enter') go.onclick(); };
    mic.onclick = () => {
      haptic();
      if (session) { bridge.stopListening(session); return; }
      if (!bridge?.listen || !bridge.canListen()) { log.textContent = 'Microfone indisponível neste celular.'; return; }
      session = bridge.listen('pt-BR', false) || 0;
      if (!session) return;
      dictationSessions.set(session, onSpeech);
      mic.classList.add('on');
      log.textContent = 'Ouvindo…';
    };

    return {
      update() {},
      destroy() { alive = false; if (session) { bridge.cancelListening(session); dictationSessions.delete(session); } },
    };
  },
};
