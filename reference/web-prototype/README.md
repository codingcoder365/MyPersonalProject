# Liar's Den

A bluffing party game at the Devil's table. Two modes, Liar's Deck and Liar's Poker, and three ways to play:

- **Solo**: you against three bots.
- **Couch / stream**: the PC or TV shows the table, everyone plays from their phone's browser with a 4-letter code. No app install.
- **Online-style**: the host plays on their own screen, and everyone else joins from their own phone or PC.

Empty seats are filled by bots (Lucky Lou, Madame Vex, Big Tony). If a player disconnects mid-game, a bot takes over their seat.

## Run it

You need [Node.js](https://nodejs.org) 18 or newer.

```
npm install
npm start
```

The terminal prints two addresses. Open the `localhost` one on your PC and pick **Host a game**. Friends on the same Wi-Fi open the other address on their phones, tap **Join a game**, and type the room code.

If phones can't connect, your PC's firewall is probably blocking port 3000. Allow Node through the firewall, or try a different network.

## How it's built

```
server.js                 Serves the game and relays room messages. Knows nothing about the rules.
public/engine.js          The whole game: rules, bots, revolver, hand evaluation. No DOM, no network.
public/ui.js              Draws the table, seats, cards, controls and the revolver scenes from a "view".
public/app.js             Menus, solo, host lobby, joining.
public/transport-ws.js    Connects app.js to server.js.
public/style.css          The look.
```

`engine.js` is the single source of truth for the rules. `E.view(game, seat)` returns only what that seat is allowed to see (their own cards, never anyone else's until a reveal).

Right now the **host's browser runs the engine** and the server just passes messages along. Private views are sent only to the player they belong to, so phones never receive each other's cards.

## Tests

`node tests/simulate.js` plays 600 full games (both modes) plus a disconnect test, and checks that no view leaks another player's hand.

## Next steps

> Note: the plan has moved to **Unity** (see `CLAUDE.md` at the project root). Steps 3 below (Electron) is superseded; the rest still applies to the Unity version.

1. **Move the engine onto the server** (anti-cheat). Right now the host's browser holds every hand, so a player who hosts could peek. `engine.js` already runs in Node (`require('./public/engine.js')`), so the server can own the game and send each player their view.
2. **Deploy the server** (Fly.io, Render, Railway, or a small VPS) so people can join from anywhere, not just your Wi-Fi.
3. **Wrap it for Steam** with Electron: point a BrowserWindow at the deployed server (or bundle `public/`), and add Steamworks through `steamworks.js`.
4. **Reconnects**: let a player who drops rejoin their seat instead of handing it to a bot.
5. **Art and sound**: real character art, animation, music and voice lines.
