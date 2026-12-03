# InfoPC

InfoPC surveille l’utilisation du CPU, du GPU et de la RAM en arrière-plan sur Windows x64. La fenêtre flottante se place en haut à droite de l’écran actif, au-dessus du bureau et des fenêtres ordinaires, y compris les applications en plein écran fenêtré. Les clics passent à travers la fenêtre et elle ne prend pas le focus. Windows peut masquer cette fenêtre en plein écran exclusif ou sur son écran sécurisé.

## Utilisation

1. Téléchargez **InfoPC.exe** depuis les [versions GitHub](https://github.com/IXSKY6000/infopc/releases).
2. Lancez l’exécutable et double-cliquez sur l’icône InfoPC dans la zone de notification, près de l’horloge. Windows peut ranger l’icône dans le menu des icônes masquées.
3. Activez les alertes et réglez leur seuil pour chaque mesure. Appuyez sur Entrée pour valider la saisie.

Les alertes de charge sont activées à 100 % au premier lancement. Si seule la RAM atteint son seuil, seule la ligne RAM apparaît. Elle se masque à l’échantillon suivant sous le seuil. Le tableau de bord affiche aussi les températures, le volume de RAM utilisé et le nom du GPU mesuré. Les alertes thermiques sont désactivées au départ. Avec plusieurs GPU, InfoPC affiche la charge du GPU le plus occupé et la température la plus élevée parmi les capteurs accessibles.

### Températures indisponibles

- **CPU.** Si un tiret apparaît sur un Ryzen Z1 Extreme, vérifiez que [PawnIO](https://pawnio.eu/) est installé. Quittez InfoPC depuis son icône près de l’horloge, puis relancez l’exécutable avec **Exécuter en tant qu’administrateur**. [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/v0.9.6) utilise ce pilote pour accéder à la sonde du processeur.
- **GPU.** InfoPC essaie aussi la télémétrie du pilote graphique Windows. Sur une Radeon intégrée, le tiret reste affiché si le pilote ne fournit aucune température exploitable.

Fermer le tableau de bord laisse la surveillance tourner. Pour l’arrêter, utilisez **Quitter** dans le menu de l’icône. Le lancement à l’ouverture de session Windows est facultatif.

## Compilation

Depuis la racine du dépôt, avec le SDK .NET 10 indiqué dans `global.json` :

```powershell
dotnet restore InfoPC/InfoPC.csproj --locked-mode
dotnet publish InfoPC/InfoPC.csproj -c Release --no-restore -o artifacts
```

Le fichier `artifacts/InfoPC.exe` contient le runtime .NET. La vérification Windows intégrée s’exécute avec `Start-Process ./artifacts/InfoPC.exe -ArgumentList '--verify' -Wait -PassThru` et doit renvoyer le code de sortie 0.

Les licences des composants LibreHardwareMonitor redistribués sont incluses dans l’exécutable et dans le dossier `InfoPC/`.
