export default async function handler(req, res) {
  const raw = String(req.query.id || "").trim();
  const match = raw.match(/(\d+)/);

  if (!match) {
    return res.status(400).json({ error: "Ingresá el ID numérico o URL del perfil de TrucksBook" });
  }

  const profileUrl = `https://trucksbook.eu/profile/${match[1]}`;

  try {
    const response = await fetch(profileUrl, {
      headers: {
        "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36",
        "Accept-Language": "es-ES,es;q=0.9"
      }
    });

    if (!response.ok) {
      return res.status(502).json({ error: "No se pudo leer el perfil de TrucksBook" });
    }

    const html = await response.text();

    const steamMatch = html.match(/https?:\/\/steamcommunity\.com\/(?:profiles|id)\/[^"'\s<]+/i);
    const steamUrl = steamMatch ? steamMatch[0] : "";

    let discord = "";
    const discordBlock = html.match(/discord[\s\S]{0,300}?>\s*([a-zA-Z0-9_.-]{2,32}(?:#\d{4})?)\s*</i);
    if (discordBlock && !/discord|steam|vista|seguidores/i.test(discordBlock[1])) {
      discord = discordBlock[1].trim();
    }

    return res.status(200).json({
      profileUrl,
      discord,
      steamUrl
    });
  } catch (err) {
    return res.status(500).json({ error: "Error consultando TrucksBook" });
  }
}
