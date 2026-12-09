import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';
import { randomUUID } from 'node:crypto';

const script = readFileSync(new URL('../../deployment/github-pages/ai-bridge.js', import.meta.url), 'utf8');
function bridge(fetch) {
  const context = { fetch, URL, Request, Response, crypto: { randomUUID }, console,
    location: { href: 'https://dennixdreal.github.io/nyp-cloud-game/' } };
  runInNewContext(script, context);
  return context.fetch;
}
const legacy = (messages, signal) => new Request('https://openrouter.ai/api/v1/chat/completions', {
  method: 'POST', signal, headers: { Authorization: 'Bearer never-forward-me', 'HTTP-Referer': 'http://localhost' },
  body: JSON.stringify({ model: 'removed:free', messages }),
});
const user = text => ({ role: 'user', content: `[Current Trust: 25/100 | Previous Topic: "LOST BAG"]\nVisitor: "${text}"` });

test('published build adapter strips credentials, preserves state and returns the legacy response shape', async () => {
  const requests = [];
  const fetch = bridge(async (url, options) => {
    requests.push({ url, options, body: JSON.parse(options.body) });
    return new Response('{"type":"dialogue","text":"Hello"}\n{"type":"result","response":{"guardDialogue":"Hello"}}\n');
  });
  const first = await fetch(legacy([{ role: 'system', content: 'untrusted old prompt' }, user('My "bag" is here.\nPlease help.') ]));
  assert.equal((await first.json()).choices[0].message.content, '{"guardDialogue":"Hello"}');
  assert.deepEqual(JSON.parse(JSON.stringify(requests[0].options.headers)), { 'Content-Type': 'application/json' });
  assert.equal(requests[0].url, 'https://nyp-game-ai-jx6fyzmahq-as.a.run.app/v1/turn');
  assert.equal(requests[0].body.currentTrust, 25);
  assert.equal(requests[0].body.lockedReason, 'LOST BAG');
  assert.equal(requests[0].body.playerText, 'My "bag" is here.\nPlease help.');
  assert.deepEqual(requests[0].body.history, []);
  await fetch(legacy([user('First turn'), { role: 'assistant', content: '{"guardDialogue":"Hello"}' }, user('Second turn')]));
  assert.equal(requests[1].body.sessionId, requests[0].body.sessionId);
  assert.equal(requests[1].body.history.length, 2);
  assert.notEqual(requests[1].body.requestId, requests[0].body.requestId);
  await fetch(legacy([user('Restart')]));
  assert.notEqual(requests[2].body.sessionId, requests[0].body.sessionId);
});

test('adapter passes unrelated assets through and converts streamed backend failures to HTTP errors', async () => {
  const calls = [];
  const fetch = bridge(async (input, options) => {
    calls.push(input);
    return options?.method === 'POST' ? new Response('{"type":"error","code":"usage_limit"}\n') : new Response('asset');
  });
  assert.equal(await (await fetch('Build/WebBuild.wasm.unityweb')).text(), 'asset');
  assert.equal(calls[0], 'Build/WebBuild.wasm.unityweb');
  const response = await fetch(legacy([user('Hello')]));
  assert.equal(response.status, 503);
  assert.equal((await response.json()).error.message, 'usage_limit');
});

test('adapter propagates a Unity request cancellation to the backend', async () => {
  const controller = new AbortController();
  let signal;
  const fetch = bridge(async (_url, options) => {
    signal = options.signal;
    controller.abort();
    signal.throwIfAborted();
  });
  await assert.rejects(() => fetch(legacy([user('Hello')], controller.signal)), { name: 'AbortError' });
  assert.equal(signal.aborted, true);
});
