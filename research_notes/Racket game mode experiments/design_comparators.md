# Design comparators and Racket experiments

Research date: **2 December 2026**. Scope: original, small experiments outside the stable Unity rules. Publisher rules establish how the comparators work; they do **not** establish that a proposed Racket variation is balanced or enjoyable. All prototype rules and numerical acceptance gates below are design proposals, not published findings. No purchased assets, copied presentation, public posting, or Unity Assets changes are required.

**Coordination update:** after reviewing the parallel research, the coordinator selected **Straight Face** (persistent hands, bounded challenge penalties) and **Open Tab** (the two-card exposure/sum direction) for the isolated playable lab. The authoritative implementation contract is [mode-lab SPEC revision1](../../experiments/mode-lab/SPEC.md). The four designs below remain the comparator researcher's evaluated proposals; Ledger, Honest Start and Pay or Pour are not represented as implemented. Open Tab intentionally differs from the suggested Two-faced Poker details, including tie remainders and offering Fold before a raise. These implementation choices still need testing.

## 1. What do the official comparators actually demonstrate?

### Takeaway

Separate three questions: whether players start with useful options, whether their decisions change the consequence, and how long a bad result removes them from meaningful play. A simpler risk display cannot by itself resolve all three. The strongest principles for Racket are a small decision vocabulary, explicitly committed stakes, and recovery at a predictable boundary.

### Cited Findings

| Comparator and source date | Verified mechanism | Design inference for Racket |
|---|---|---|
| **Skull**, English rules ©2023, accessed 2026-12-02 | Everyone starts with three flowers and one skull. Players place or open bidding, then raise or pass. The challenger must reveal their own discs before opponents' discs. A failed challenge costs a disc; winning twice can end the game. Elimination still exists. | Starting resources can be symmetric while bluffing decisions remain asymmetric. A self-imposed risk makes a boast more accountable than merely choosing someone else to punish. [Official rules, pp.3–9](https://cdn.svc.asmodee.net/production-spacecowboys/uploads/2025/11/SKULL_RULES_EN.pdf) |
| **Love Letter**, current linked English rules ©2025, accessed 2026-12-02 | The turn is draw one, choose one of two to play. Discards remain visible. Being eliminated removes a player from the current round; everyone is dealt back into the next one. Highest remaining card or last remaining player wins the round, and favor tokens determine the match. | Short, clearly bounded heats can preserve a dramatic loss without excluding a player from the whole gathering. A visible record can support deduction without extra rules text. [Official rules, pp.4–7](https://cdn.svc.asmodee.net/production-zman/uploads/2026/04/LL_Rulebook_with_Bag.pdf) |
| **No Thanks!**, English rules ©2024, version1.0, accessed 2026-12-02 | A player accepts a public card and its accumulated counters, or spends one counter to refuse. Counters are both refusal resources and end-game points; running out forces acceptance. The base game ends when its deck is taken. | An unattractive event becomes a decision when refusing has a visible opportunity cost. Do not add a free, unlimited escape that invalidates the central risk. [Official rules, pp.2–10](https://blog.amigo-spiele.de/content/ap/rule/02455-GB-AmigoRule.pdf) |
| **Diamant**, current publisher listing says release2024; linked English rulebook edition date not established; accessed 2026-12-02 | Players can continue exploring or return to protect their collected treasure; a trap can send them back without those finds. The publisher describes the choice as risking current gains versus banking them. | Risk is more legible when a player can identify what is already safe and what is currently exposed. This supports separating a Poker pot from a punishment probability. [Publisher description](https://iellogames.com/jeux/diamant/); [linked English rulebook, p.2](https://iellogames.com/wp-content/uploads/2016/10/Diamant_Rulebook_EN_V1_Light.pdf) |
| **Coup**, publisher lists release2012 and a15-minute duration; accessed 2026-12-02 | The publisher explicitly describes a last-player-with-influence objective. | Elimination is not automatically a design failure. Its duration and the actions leading to it need testing in Racket rather than a universal prohibition. This page is not evidence for exact challenge rules or actual observed game length. [Official product page](https://indieboardsandcards.com/our-games/coup/) |

The Skull designer describes wanting poker-like social influence with simple equipment and reports repeated unsuccessful prototypes before removing nonessential rules. The same interview identifies first-player position as strategically important. Treat these as the designer's observations, not an experimental result establishing a universal recipe. The interview is undated in the retrieved PDF; accessed2026-12-02. [Publisher-hosted designer interview, pp.1–3](https://cdn.svc.asmodee.net/production-spacecowboys/uploads/2025/11/Skull_INTERVIEW_EN-2.pdf)

Racket currently has materially different risks in its two modes: Deck advances a persistent personal chamber; Poker converts a per-hand wager into a later chance of elimination, including for ordinary folds. The current C# also includes optional First Out and Shifty settings beyond the older main design document. Use current engine code as the experiment baseline, not an assumption that the earlier document describes every current option. [Local design document](../../docs/GAME_DESIGN.md); [Deck engine](../../Assets/LiarsDen/Core/GameEngine.Deck.cs); [Poker engine](../../Assets/LiarsDen/Core/GameEngine.Poker.cs)

### Inferences

- **Agency should be causal, not cosmetic.** Selecting a glass from visually shuffled identical risks is not the same kind of agency as choosing how much to stake or whether to expose a card.
- **Distinguish learning cost from strategic depth.** One public target and a few decisions may leave room for bluffing; several meanings of “call,” a changing probability, hand rankings, and a fold that still punishes are separate concepts a newcomer must reconcile.
- **Preserve social tension, vary the consequence.** Keep the same cast, confident claims, deliberate pauses and reveal spectacle in an experiment so a scoring change is not confused with a complete aesthetic redesign.
- **Do not copy named powers or stack modifiers.** The experiments below borrow broad principles, not another game's artwork, text, character identities or complete rules structure. Novelty against every published game is not established.

### Gaps

- No primary source here supplies controlled measurements of downtime tolerance, perceived fairness, rematch rates or learnability for Racket's audience. Publisher age/duration labels are not measurements of this prototype.
- The rules demonstrate mechanisms, not that those mechanisms caused commercial success. No sales or retention claims are needed for the recommendation.
- Some indexed publisher PDFs failed subsequent fetching. Only the successfully retrieved rule content and accessible publisher claims above support the comparison; no unsupported Cockroach Poker details were carried forward.

## 2. Which four original twists are worth testing?

### Takeaway

**Build Devil's Ledger first** to isolate how short scoring heats change Deck. **Build Two-faced Poker separately** to test a clear, distinctive bluff hook. Honest Start and Pay or Pour are smaller follow-up experiments; do not silently combine them with the first build.

### Cited Findings

The relevant external precedents are limited: equal starting resources and self-accountable commitments in [Skull](https://cdn.svc.asmodee.net/production-spacecowboys/uploads/2025/11/SKULL_RULES_EN.pdf), re-entry between scoring rounds in [Love Letter](https://cdn.svc.asmodee.net/production-zman/uploads/2026/04/LL_Rulebook_with_Bag.pdf), an explicit price for refusal in [No Thanks!](https://blog.amigo-spiele.de/content/ap/rule/02455-GB-AmigoRule.pdf), and a bank-versus-risk choice in [Diamant](https://iellogames.com/jeux/diamant/). The following rules are authored hypotheses, not adaptations endorsed by those publishers.

### Inferences

#### A. Devil's Ledger — fixed-rank bluffing, short scoring heats

**Question:** Does earning money from accepted claims feel fairer and more actionable than waiting to see whether one mistake eliminates you?

**Playable first specification:**

1. Keep the normal fixed table rank, five private cards, jokers, and one-to-three-card claims. Do not add rank cycling, guaranteed cards, special character powers or Shifty composition.
2. Use one heat per participating seat, rotating the first player so everybody starts once. Four seats therefore play four heats; a longer test can use two full rotations. All players return for every heat.
3. A claim remains pending until the next player acts. If that player makes a new claim, the previous player earns one point per pending card; those points are now banked. Never score the same claim twice.
4. If instead challenged, reveal only that pending claim. If truthful, the claimant earns its card-count points and the caller loses one point. If false, the claimant earns nothing and loses one point per claimed card; the correct caller earns one point. The heat ends immediately after this adjudication.
5. When a claim empties its owner's hand, the next player must **Accept** or **Liar**. Accept banks that final claim's card-count points and ends the heat. No separate first-out bonus in the initial experiment. Highest total after the scheduled heats wins; ties share victory.
6. No points for merely being alive, no hidden randomness in point settlement, and no between-heat elimination. A Devil receipt stamp or brief failed-drink gag can accompany the already-known consequence; it must not imply a second secret chance to change the score.

**Why bluff at all?** An accepted false claim earns the same pending payout as an accepted truthful claim, while exposing a larger bluff loses more. Truthful cards are finite. This creates an incentive to get an off-rank bundle accepted without claiming that a useful equilibrium has been proven.

**Teaching cost / phone fit:** Low-to-medium: preserve Play/Liar; add a pending receipt and “accepted cards earn points.” Final empty-hand Accept already resembles an existing public choice. The spectator sees pending amount, banked scores and public verdict, never an undisclosed card's truth.

**Exploit risks:** Early seats may farm accepted claims before an early challenge ends a heat; players may challenge constantly rather than build a narrative; a trusted player may always dump three cards; two humans may collude through intentional calls. Rotation controls starting opportunity, not all of those incentives. Record both per-seat opportunity and profit. A bot must not know the pending truth when choosing to challenge.

**What would disprove it:** In paired human sessions, fewer than half prefer it to the same fixed-rank elimination baseline; challenge spam leaves players repeatedly without a decision; or an information-blind fixed policy reliably beats informed mixed play. If payout arithmetic takes more attention than the bluff, reduce the scoring vocabulary before adding features.

#### B. Two-faced Poker — choose which half of your strength to advertise

**Question:** Can a readable display-versus-secret choice carry the casino bluff without Hold'em's ranking and four betting streets?

**Playable first specification:**

1. Use normal cards and deal two privately to each player. Each player privately chooses one to expose; reveal all chosen cards together. The other card stays private. Strength is the sum of both ranks:2–10, J11, Q12, K13, A14. Show these values on the phone; suits do not break ties.
2. Everyone antes one coin. One betting round begins with the rotating starter. Before a raise, a player can **Show for1** or make the single allowed **Raise to2**. There is no free fold button at this stage because checking costs nothing extra.
3. If someone raises, every other remaining player gets exactly one response: **Add1 / Stay for2**, or **Leave / Lose1**. Earlier checkers also respond. No re-raise, all-in, card swap, extra street or later random punishment.
4. If only one player remains, they take the pot without revealing their private card. Otherwise reveal only remaining players' private cards and award the pot to the highest sum. Split tied pots equally in whole coins; the House visibly keeps any indivisible remainder.
5. Play one full rotation of heats initially. Give equal fresh spending capacity each heat and record net profit, so nobody becomes unable to participate through an empty bankroll. With a maximum commitment of two, no separate stack-management rule is needed. Highest accumulated net profit wins.

**Distinct hook:** The player chooses whether to advertise the strong card and conceal weakness, or expose a weak card and invite mistaken confidence. Bluffing must affect a rival's choice; late raises that cannot induce any further decision should not be offered.

**Teaching cost / theatre:** Medium, but one numeric comparison and one capped betting round. Phones show “Your total,” “Visible to others,” and exact additional cost; TV shows the exposed card and committed coins. The Devil reveals the hidden half and sweeps the pot, preserving the existing theatrical role without pretending a fold is a safe escape from a separately hidden punishment.

**Exploit risks:** Always exposing the lower or higher card might dominate; public high cards may make decisions trivial; a two-coin cap may make bluffing too cheap or too weak; short samples may merely reward lucky totals. Fold is available only when facing an additional cost. No claims of strategic balance until mixed-policy and human tests.

**What would disprove it:** Players cannot explain which part of their hand is public, or why a raise could win without the highest total; one exposure rule dominates across seat rotations; opponents always match regardless of visible information; or participants miss the existing poker structure more than they enjoy the simpler duel.

#### C. Honest Start — deal one guaranteed genuine table-rank card

**Isolated modifier:** Choose the table rank before dealing. Deal one card of that rank privately to every participating player, then deal four random cards each from the remaining standard twenty-card deck. Preserve all remaining Deck rules and outcomes. Everyone knows the guarantee, but neither the full hand nor the eventual play is exposed. For the standard composition and up to four seats there are enough copies to make this legal; re-check feasibility before combining with another composition.

**Hypothesis:** Removing a completely unsupported opening might make the first bluff feel chosen, while the rest of the hand remains uncertain. It also tests a principle different from removing elimination.

**Risk / teaching / rejection:** Low teaching cost: one sentence. It could make early challenges so unattractive that everyone mechanically spends their guaranteed card first; it does not fix random elimination or waiting. Reject if first-rotation decisions become scripted or fairness ratings fail to improve. Do not combine with Ledger until the separate effects are understood.

#### D. Pay or Pour — a once-per-match visible refusal price

**Isolated alternative consequence:** In a scoring experiment, a player who loses a challenge can once per match accept a fixed **−1 point** settlement rather than the offered risky **0-or−2 point** drink. The drink uses a single public probability and cannot eliminate anyone. At fifty percent these choices have equal expected point loss but different variance; the refusal resource is visibly consumed. Decide before the outcome is generated or revealed. This replaces an experiment's loss settlement; it is not an extra penalty stacked onto it.

**Hypothesis:** Letting a player explicitly select certainty once may improve ownership of a bad result while keeping the Devil's dramatic offer. Near the end, a leader and a trailing player may rationally value variance differently.

**Risk / teaching / rejection:** Medium: it adds a resource and a second decision exactly at the dramatic moment. A constant probability may become repetitive; people may always take the same option; a fifty-percent gamble could feel worse than the current chamber. Reject if nobody deliberates, if the offer slows every reveal, or if players mistake cosmetic glass selection for new information. This is lower priority than the two complete prototypes above.

### Gaps

- No live or simulated results for these exact authored rules are claimed here. “No dominant always-truth/always-fold policy” is a test objective, not an established property.
- The short-heat scoring experiments change what counts as winning. Preferences about one dramatic survivor versus accumulated profit must be asked directly rather than inferred from a rulebook.
- Two-faced Poker is a separate mode experiment, not a drop-in patch to the current authoritative Poker serializer or betting rules.

## 3. What should tonight's prototypes measure and preserve?

### Takeaway

Run one controlled comparison at a time. Ship playable experiments in an isolated harness, record what players actually choose, and promote only the version that remains clear and interesting after its novelty wears off.

### Cited Findings

- The current stable rules distinguish fixed-rank Deck from per-hand danger-betting Poker; the experiments should have explicit labels and separate scores, not silently alter an existing room's rules. [Current Deck engine](../../Assets/LiarsDen/Core/GameEngine.Deck.cs); [current Poker engine](../../Assets/LiarsDen/Core/GameEngine.Poker.cs)
- Skull's own designer reports many failed prototypes and emphasizes that turn position matters. That supports testing rotations and trimming a failed idea rather than treating one evening's excitement as proof. [Publisher interview](https://cdn.svc.asmodee.net/production-spacecowboys/uploads/2025/11/Skull_INTERVIEW_EN-2.pdf)

### Inferences

**Minimal test matrix:**

| Test | Hold constant | Change | Suggested rejection signal |
|---|---|---|---|
| Deck baseline versus Ledger | Same fixed rank, composition, five cards, one-to-three claims, cast and reveal treatment | Only points/heat ending versus elimination | Repeated zero-action heats; challenge spam; fewer repeat-play requests |
| Baseline versus Honest Start | Same elimination and challenge rules | Initial dealing procedure only | Scripted first orbit without better agency ratings |
| Current Poker versus Two-faced Poker | Same people and approximate total session duration | Public/private display choice, comparison and capped wager | Players still cannot state fold cost and showdown criterion after one practice heat |

**Useful telemetry:** per-seat decisions and time between decisions; time excluded from decisions; truthful/false plays by count; challenge rate and accuracy; point changes by cause; fraction of possible moves actually chosen; round length; exposure choices and fold/match/raise rates. Store only experiment-local IDs and public outcomes in analysis logs. A simulator may use hidden state to score outcomes, but bot policies must receive only their own cards and legal public information.

**Small human checks, proposed rather than validated thresholds:** after one practice heat, ask each person to predict the cost of three example choices before clicking. Aim for at least four correct predictions out of five and no repeated explanation of the same rule. After each paired variant ask: “What could you have done differently?”, “Did the loss feel earned?”, and “Play that one again?” Observe whether the explanation names a decision rather than only luck. With a small family group these are qualitative signals, not statistically significant findings.

**Exploit screening before promotion:** rotate every seat; test aggressive bluff-three, smallest-true-first, challenge-often, challenge-only-when-impossible and public-information mixed policies. For Two-faced Poker compare expose-high/expose-low/mixed against always-match/threshold-match/bluff-raise policies. Match paired deals/seeds where appropriate, report policy assumptions, and do not label simulation win rate as human fun. Repeatedly high performance by a low-information policy is a reason to inspect incentives, not automatically proof of dominance.

**Authority and compatibility:** the host owns deals, scoring, phase changes and betting responses. Phones send only intended actions; they never declare their own truth, score, pot award or successful challenge. Keep the original game's room/match protocol unchanged tonight by using a separate experiment harness. A later integrated mode needs a frozen settings field and build compatibility gate. For hotseat, hide the previous hand before the next player takes the device; the shared screen must not receive all private cards merely because the prototype runs on one machine.

**Recommended order:** Ledger first, then Two-faced Poker. Do not simultaneously add rank cycling, random event cards, trait powers, revenge targeting, ghost sabotage, side betting, or the other two modifiers. Those would make a preference impossible to attribute and create additional opportunities for kingmaking or downtime.

### Gaps

- Statistical balance, accessibility across phone sizes, network reconnect semantics for a new mode, and multiplayer collusion have not been established by this research. These remain implementation/playtest tasks.
- “Original” here means newly proposed for this project using general design principles. This is not an exhaustive novelty or intellectual-property review.
