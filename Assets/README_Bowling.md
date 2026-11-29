# Mini-jeu Bowling : quilles et score (Unity / XR)

Scripts à copier dans `Assets/Minigames/Bowling/Scripts/`. Namespace : `Amanclefi.Bowling`.
Compatible avec Unity 2022 et Unity 6 (`velocity` / `linearVelocity` gérés automatiquement). Seule dépendance : TextMeshPro, pour le tableau des scores.

| Script | Rôle |
|---|---|
| `BowlingScore.cs` | Logique de score pure C# : strike, spare, dernière frame à 3 lancers, symboles X / - |
| `BowlingPin.cs` | Une quille : détecte si elle est tombée, se remet en place, se balaie |
| `PinSetter.cs` | Les 10 quilles : placement en triangle, comptage, balayage, remise en place |
| `BowlingBall.cs` | Boule : retour au rack + aide au lancer en VR |
| `BowlingLaneZone.cs` | Triggers : ligne de faute (début du lancer) et fosse (fin du lancer) |
| `BowlingGameManager.cs` | Déroulé de la partie, tours des joueurs, events |
| `BowlingScoreboard.cs` | Tableau des scores en texte (TMP) |

## Mise en place dans la scène

1. **Prefab quille**
   - Le pivot doit être **à la base** de la quille.
   - Composants : `Rigidbody` (masse ≈ 1.5, Interpolate, Collision Detection *Continuous*), `CapsuleCollider` ou `MeshCollider` convexe, `BowlingPin`.
   - Taille réelle : environ 38 cm de haut et 12 cm de diamètre.
2. **PinSetter**
   - Créer un GameObject vide placé à l'emplacement de la quille n°1, avec son **axe bleu (Z) orienté vers le fond de la piste**.
   - Ajouter `PinSetter`, glisser le prefab dans le champ prévu, puis clic droit sur le composant → **Spawn Pins**. Les gizmos jaunes montrent le triangle.
3. **Boule**
   - Composants : `Rigidbody` (masse 5 à 7, Continuous Dynamic), `SphereCollider`, `XR Grab Interactable` avec **Throw On Detach** coché, `BowlingBall`.
   - Créer un Transform vide « BallReturnPoint » au niveau du retour de boule et le glisser dans `returnPoint`.
4. **Ligne de faute** (`BowlingLaneZone`, type *FoulLine*)
   - Un BoxCollider en trigger **fin et bas** (≈ 15 cm de haut), placé **environ 50 cm après** la vraie ligne.
   - Comme ça, seule une boule qui roule le déclenche : une boule tenue en main ou un joueur qui avance ne le déclenche pas.
5. **Fosse** (`BowlingLaneZone`, type *Pit*)
   - Un grand trigger derrière les quilles, qui couvre aussi le bout des gouttières.
6. **GameManager**
   - Ajouter `BowlingGameManager` et y glisser le PinSetter et la boule.
   - Le champ `laneDirection` prend le PinSetter par défaut.
   - Régler `framesPerGame` : 5 par défaut, 10 pour une partie officielle.
7. **Tableau**
   - Ajouter un `TextMeshPro` (3D) ou un Canvas world-space avec `BowlingScoreboard`.
   - Utiliser une police lisible, alignée à gauche.

Physique : laisser `Fixed Timestep` à 0.02 ou moins, sinon la boule peut traverser les quilles.

## Déroulé d'un lancer

```
WaitingForThrow → (la boule passe la ligne de faute) → BallRolling
BallRolling     → (boule dans la fosse, arrêtée ou 8 s écoulées) → Settling
Settling        → (quilles immobiles, au moins 1,5 s) → comptage + score
  frame finie                      → joueur suivant, 10 quilles remises
  strike/spare en dernière frame   → 10 quilles remises
  sinon                            → quilles tombées retirées, celles debout redressées
→ boule renvoyée au rack → WaitingForThrow (ou GameOver)
```

Une quille compte comme **tombée** dans l'un de ces cas : elle penche de plus de 20°, elle a glissé de plus de 15 cm, ou elle est tombée dans la fosse. Ces seuils se règlent sur `BowlingPin`.

## Brancher sur le plateau (hub)

```csharp
// Depuis le hub, avant de charger la scène, ou depuis un script de la scène bowling :
FindFirstObjectByType<BowlingGameManager>().StartGame(new[] { "Clément", "Antoine", "Filip", "Amine" });

// Récupérer les scores à la fin, sans référence à la scène :
BowlingGameManager.GameFinished += scores => {
    // scores[i] = score du joueur i → attribuer des pièces / étoiles, puis revenir au plateau
};
```

Dans ce cas, décocher `startOnAwake` si c'est le hub qui lance la partie. Les UnityEvents `onStrike`, `onSpare`, `onMiss`, `onPinsKnocked`, `onTurnChanged` et `onGameOverWinner` servent à brancher les sons, les FX et les textes « STRIKE! » directement dans l'Inspector.

## Réglages VR utiles

Dans `BowlingBall` :
- `speedMultiplier` (1.5 par défaut) et `minLaunchSpeed` compensent les lancers mous. Mettre 1 et 0 pour désactiver l'aide.
- `straighten` redresse légèrement la trajectoire. 0 = physique pure.

Si les quilles tremblent au respawn, augmenter `Rigidbody > Sleep Threshold` ou mettre le `Physic Material` des quilles à Bounciness 0.
