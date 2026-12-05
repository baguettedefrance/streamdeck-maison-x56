# 🎛️ Streamdeck maison : une deuxième vie pour une manette des gaz X56

> 🚧 **Projet en cours, pas encore fini.** Tout ce qui est ici marche chez moi, mais les pièces finales n'ont pas encore toutes été imprimées et testées, et le programme PC évolue encore. Les retours sont les bienvenus !

Tu as une **manette des gaz (throttle) Logitech / Saitek X56** cassée, ou qui dort dans un placard ? Ne la jette pas !

Ce projet récupère **sa carte électronique USB d'origine**, ses **potentiomètres** et ses **switches** pour en faire un petit boîtier de bureau qui contrôle le son du PC :

- 🎚️ **4 potards** = volume **par application** (par ex. Discord, le navigateur, un jeu…)
- 🔘 **7 switches** = couper le micro, couper le son, lecture/pause, piste suivante, changer de sortie audio…
- 💬 petites notifications à l'écran quand tu coupes ou remets le micro

Pas de microcontrôleur à acheter, pas de code à flasher : la carte du X56 est déjà vue par Windows comme une manette, un petit programme PC fait le reste.

![Aperçu du boîtier](impression_3d/FINAL/apercu_assemble.png)

**Les STL sont gratuits**, sers-toi, modifie, imprime. 🙂

---

## 📦 Ce qu'il te faut

Récupéré sur le throttle X56 :
- la carte USB principale (réf. **X56-0100IG**, environ 60 × 57 mm), avec son câble USB ;
- 4 potentiomètres **50KB** (axe fileté + écrou) avec leurs câbles ;
- les 7 switches à retour au centre sur leurs 2 petites cartes (une de 3, une de 4) ;
- les vis d'origine (pour fermer le boîtier).

En plus :
- une imprimante 3D (testé sur une Elegoo Centauri Carbon 2) ;
- du PLA/PETG pour la coque et le socle, un peu de **TPU** pour les patins ;
- 4 vis M3 (ou les vis autotaraudeuses du X56).

Pour démonter le X56, les guides iFixit du throttle X56 aident beaucoup.

## 🖨️ Impression 3D

Tout est dans [`impression_3d/`](impression_3d/), avec une image d'aperçu à côté de chaque STL.

| Dossier | Contenu | À quoi ça sert |
|---|---|---|
| [`V1/`](impression_3d/V1/) | gabarit de perçage, support de carte à clips | trouver les bons diamètres de trous, tester la tenue de la carte |
| [`V2/`](impression_3d/V2/) | plaques de test pour les 2 cartes de switches | vérifier l'écartement des switches |
| [`V3/`](impression_3d/V3/) | plaque B corrigée (+1 mm, +2 mm) | ajuster le switch du bout de la carte B |
| [`FINAL/`](impression_3d/FINAL/) | **coque, socle, patins TPU** | le boîtier complet |

Le dossier [`apercu/`](apercu/) contient les tout premiers rendus de la forme (avant les tests), gardés pour l'historique.

**Conseil :** imprime d'abord les petites pièces de test (V1 à V3), elles prennent quelques minutes et évitent de rater une grosse impression.

Cotes validées chez moi :
- trous des potards : **7,5 mm**
- trous des switches : **12 mm**
- coque : 170 × 105 mm, inclinée d'environ 10° (32 mm devant, 50 mm derrière)

Pièces finales :
1. `1_coque_imprimer_dessus_sur_plateau.stl` : imprimer **le dessus posé sur le plateau** ;
2. `2_socle.stl` : support de carte à clips (sans vis), passages de câbles, rebord de centrage ;
3. `3_patins_TPU_x4.stl` : 4 patins antidérapants, en TPU.

| Assemblé | Socle | Coque (dessous) |
|---|---|---|
| ![](impression_3d/FINAL/apercu_assemble.png) | ![](impression_3d/FINAL/apercu_socle.png) | ![](impression_3d/FINAL/apercu_coque_dessous.png) |

⚠️ Les mesures viennent de **mon** X56. Si ta version est différente, imprime les tests V1/V2 et adapte les scripts (voir plus bas).

## 💻 Programme PC (Windows)

Le programme **Streamdeck maison** ([`code/programme_pc/`](code/programme_pc/)) tourne dans la zone de notification de Windows :

- lit la carte X56 comme une manette ;
- règle le volume de chaque appli avec un potard (calibrage, zone morte, courbe, lissage anti-sauts) ;
- associe une action à chaque switch (micro, son, couper une appli, lecture, pistes, sortie audio) ;
- affiche des notifications personnalisables (texte, couleur, position) ;
- se lance avec Windows si tu veux.

**Installation :** pas encore d'exe téléchargeable, il arrivera quand le programme sera plus stable. En attendant, compile-le toi-même (voir ci-dessous). Il faut le **.NET 10** (SDK pour compiler, Desktop Runtime pour lancer). Les réglages sont enregistrés dans un `config.json` à côté de l'exe.

**Compiler soi-même :** le code source est dans [`code/programme_pc/source/`](code/programme_pc/source/) (C# .NET 10, WinForms) :

```
cd code/programme_pc/source
dotnet build -c Release
```

## 🧩 Modifier les modèles 3D

Les STL sont générés par des scripts Python dans [`code/modeles_3d/`](code/modeles_3d/) (bibliothèque [manifold3d](https://github.com/elalish/manifold)). Toutes les cotes sont en haut des fichiers.

```
pip install -r code/modeles_3d/requirements.txt
python code/modeles_3d/final.py
```

Les fichiers générés arrivent dans `code/modeles_3d/sortie/`.

## 🗺️ Où en est le projet

- [x] carte X56 récupérée et reconnue par Windows (4 axes, 7 switches)
- [x] tests de perçage et d'écartement des switches (V1 → V3)
- [x] programme PC : volumes par appli, boutons, notifications
- [ ] impression et montage du boîtier final
- [ ] photos du vrai boîtier monté
- [ ] guide de câblage / démontage plus détaillé

## 📜 Licences

- **Code** (programme PC et scripts Python) : [MIT](LICENSE)
- **Modèles 3D (STL) et images** : [CC BY 4.0](LICENSE-STL.md), libres d'utilisation, même commerciale, en citant ce dépôt.

Projet perso, non affilié à Logitech ni à Saitek. X56 est une marque de ses propriétaires respectifs. Tu démontes ton matériel à tes risques. 😉

---

## 🇬🇧 English (short version)

> 🚧 **Work in progress.**

Got a broken or unused **Logitech / Saitek X56 throttle**? This project reuses its **original USB board** (X56-0100IG, seen by Windows as a game controller), its **4 potentiometers** and **7 switches** to build a small desk box that controls your PC audio: per-app volume knobs, mic/sound mute buttons, media keys, and on-screen notifications. No microcontroller, no firmware.

- `impression_3d/`: free STL files (test pieces V1–V3, final case, base and TPU feet), each with a preview image.
- `code/programme_pc/`: Windows tray app (C# .NET 10). No prebuilt exe yet: build it with `dotnet build -c Release`.
- `code/modeles_3d/`: Python scripts (manifold3d) that generate the STLs, all dimensions at the top of each file.

Code under MIT, 3D models and images under CC BY 4.0. Not affiliated with Logitech or Saitek.
