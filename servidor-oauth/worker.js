// Servidor de conexión de Vortexs Live (Cloudflare Worker, en https://oauth.vortexs.es).
// Kick y Restream piden el "secreto" de una app de desarrollador para iniciar sesión. Ese secreto
// no puede ir dentro de Vortexs Live (cualquiera lo sacaría del .exe), así que vive aquí, como
// variable secreta de Cloudflare. El programa abre la página de autorización con el client_id
// público (GET /config) y, cuando el navegador vuelve a http://localhost:17563/callback con el
// código, se lo manda aquí (POST /token/kick o /token/restream). Este servidor le añade el
// secreto, lo cambia por los tokens en Kick o Restream y devuelve la respuesta tal cual.
// No guarda nada: ni códigos, ni tokens, ni registros con datos de nadie.

const REDIRECT = 'http://localhost:17563/callback';

const PLATFORMS = {
  kick: {
    tokenUrl: 'https://id.kick.com/oauth/token',
    id: env => env.KICK_CLIENT_ID,
    secret: env => env.KICK_CLIENT_SECRET,
    // Kick quiere el client_id y el secreto en el formulario.
    build: (form, env) => {
      form.set('client_id', env.KICK_CLIENT_ID);
      form.set('client_secret', env.KICK_CLIENT_SECRET);
      return { body: form.toString(), headers: { 'Content-Type': 'application/x-www-form-urlencoded' } };
    }
  },
  restream: {
    tokenUrl: 'https://api.restream.io/oauth/token',
    id: env => env.RESTREAM_CLIENT_ID,
    secret: env => env.RESTREAM_CLIENT_SECRET,
    // Restream los quiere en la cabecera (Basic).
    build: (form, env) => ({
      body: form.toString(),
      headers: {
        'Content-Type': 'application/x-www-form-urlencoded',
        'Authorization': 'Basic ' + btoa(env.RESTREAM_CLIENT_ID + ':' + env.RESTREAM_CLIENT_SECRET)
      }
    })
  }
};

function json(obj, status) {
  return new Response(JSON.stringify(obj), { status: status || 200, headers: { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' } });
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);

    if (request.method === 'GET' && url.pathname === '/config') {
      const out = {};
      for (const k of Object.keys(PLATFORMS)) {
        const id = PLATFORMS[k].id(env);
        if (id && PLATFORMS[k].secret(env)) out[k] = { client_id: id };
      }
      return json(out);
    }

    const m = /^\/token\/(kick|restream)$/.exec(url.pathname);
    if (request.method === 'POST' && m) {
      const p = PLATFORMS[m[1]];
      if (!p.id(env) || !p.secret(env)) return json({ error: 'not_configured' }, 503);
      const text = await request.text();
      if (text.length > 8192) return json({ error: 'too_large' }, 413);
      const incoming = new URLSearchParams(text);
      const grant = incoming.get('grant_type');
      // Solo lo justo: cambiar un código o renovar una sesión, y siempre volviendo a este PC.
      const form = new URLSearchParams();
      form.set('grant_type', grant || '');
      if (grant === 'authorization_code') {
        if (incoming.get('redirect_uri') !== REDIRECT) return json({ error: 'invalid_redirect_uri' }, 400);
        form.set('code', incoming.get('code') || '');
        form.set('redirect_uri', REDIRECT);
        if (incoming.get('code_verifier')) form.set('code_verifier', incoming.get('code_verifier'));
      } else if (grant === 'refresh_token') {
        form.set('refresh_token', incoming.get('refresh_token') || '');
      } else {
        return json({ error: 'unsupported_grant_type' }, 400);
      }
      const req = p.build(form, env);
      const r = await fetch(p.tokenUrl, { method: 'POST', headers: req.headers, body: req.body });
      return new Response(await r.text(), { status: r.status, headers: { 'Content-Type': r.headers.get('Content-Type') || 'application/json', 'Cache-Control': 'no-store' } });
    }

    if (url.pathname === '/') return new Response('Vortexs Live · servidor de conexión', { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
    return json({ error: 'not_found' }, 404);
  }
};
