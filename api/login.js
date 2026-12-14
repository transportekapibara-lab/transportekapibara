export default async function handler(req, res) {
  if (req.method !== 'POST') {
    return res.status(405).json({ ok: false, message: 'Método no permitido.' });
  }

  const { user, password } = req.body || {};
  const u = String(user || '').trim().toLowerCase();
  const p = String(password || '');

  let users = [];
  try {
    users = JSON.parse(process.env.ADMIN_USERS_JSON || '[]');
  } catch {
    return res.status(500).json({ ok: false, message: 'Error de configuración en el servidor.' });
  }

  const match = users.find(
    (acc) => String(acc.user || '').trim().toLowerCase() === u && String(acc.pass || '') === p
  );

  if (!match) {
    return res.status(401).json({ ok: false, message: 'Usuario o contraseña incorrectos.' });
  }

  return res.status(200).json({
    ok: true,
    user: match.user,
    avatar: match.avatar || 'carpinchito.png'
  });
}