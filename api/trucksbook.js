export default async function handler(req, res) {
  res.setHeader("Content-Type", "application/json; charset=utf-8");

  const raw = String(req.query?.id ?? "").trim();
  if (!raw) {
    return res.status(400).json({
      error: "Ingresá el ID numérico o URL del perfil de TrucksBook"
    });
  }

  const profileMatch =
    raw.match(/trucksbook\.eu\/(?:profile|driver|user)\/(\d+)/i) ||
    raw.match(/(?:^|[^0-9])(\d{2,12})(?:$|[^0-9])/);

  if (!profileMatch) {
    return res.status(400).json({
      error: "No se encontró un ID numérico válido en el texto ingresado"
    });
  }

  const profileId = profileMatch[1];
  const profileUrl = `https://trucksbook.eu/profile/${profileId}`;

  const controller = new AbortController();
  const timeoutId = setTimeout(() => controller.abort(), 9000);

  try {
    const response = await fetch(profileUrl, {
      method: "GET",
      redirect: "follow",
      signal: controller.signal,
      headers: {
        "User-Agent":
          "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
        Accept:
          "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,*/*;q=0.8",
        "Accept-Language": "es-AR,es;q=0.9,en;q=0.8",
        Referer: "https://trucksbook.eu/"
      }
    });

    clearTimeout(timeoutId);

    if (!response.ok) {
      return res.status(502).json({
        error: `TrucksBook respondió con estado ${response.status} al consultar el perfil`,
        profileUrl,
        discord: "",
        steamUrl: ""
      });
    }

    const html = await response.text();

    const isChallenge =
      /cf-browser-verification|challenge-platform|just a moment\.\.\.|enable javascript and cookies to continue/i.test(
        html
      );

    let steamUrl = "";
    const steamMatches = html.match(
      /https?:\/\/steamcommunity\.com\/(?:profiles\/\d+|id\/[a-zA-Z0-9_-]+)\/?/gi
    );
    if (steamMatches && steamMatches.length) {
      steamUrl = steamMatches[0].replace(/\/+$/, "");
    } else {
      const steamId64Match = html.match(/7656119\d{10}/);
      if (steamId64Match) {
        steamUrl = `https://steamcommunity.com/profiles/${steamId64Match[0]}`;
      }
    }

    let discord = "";
    const discordPatterns = [
      /(?:discord|fa-discord)[\s\S]{0,450}?<[^>]+>\s*([a-z0-9_.]{2,32}(?:#\d{4})?)\s*</i,
      /(?:discord|fa-discord)[\s\S]{0,450}?(?:title|data-discord|value)=["']([a-z0-9_.]{2,32}(?:#\d{4})?)["']/i,
      /\b([a-z0-9_]{2,32}_\d{4,6})\b/i
    ];

    const blockedWords = new Set([
      "discord",
      "steam",
      "trucksbook",
      "vista",
      "seguidores",
      "seguidos",
      "perfil",
      "profile",
      "cuenta",
      "dlcs",
      "undefined",
      "null"
    ]);

    for (const rx of discordPatterns) {
      const m = html.match(rx);
      if (m && m[1]) {
        const candidate = m[1].trim();
        if (!blockedWords.has(candidate.toLowerCase())) {
          discord = candidate;
          break;
        }
      }
    }

    return res.status(200).json({
      ok: true,
      profileId,
      profileUrl,
      discord,
      steamUrl,
      blockedBySite: isChallenge && !discord && !steamUrl,
      warning:
        isChallenge && !discord && !steamUrl
          ? "TrucksBook mostró una pantalla de verificación al servidor; podés cargar Discord y Steam a mano."
          : ""
    });
  } catch (err) {
    clearTimeout(timeoutId);
    const isAbort = err?.name === "AbortError";
    return res.status(502).json({
      error: isAbort
        ? "Tiempo de espera agotado al consultar TrucksBook"
        : `Error al consultar TrucksBook: ${err?.message || "fallo de red"}`,
      profileUrl,
      discord: "",
      steamUrl: ""
    });
  }
}
