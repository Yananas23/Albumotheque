# Albumothèque

Albumothèque est une bibliothèque musicale virtuelle : les visiteurs peuvent découvrir un catalogue d'albums, tandis que les membres peuvent créer leur collection, noter les albums, commenter et proposer de nouvelles sorties.

## Fonctionnalités

- Accueil éditorial avec albums mis en avant, dernières sorties et albums populaires.
- Catalogue avec recherche, filtres, tri et pagination.
- Fiches détaillées avec notes et commentaires.
- Profil utilisateur : favoris, notes, commentaires et suggestions.
- Administration protégée par le rôle Keycloak `Admin` : modération, sélection éditoriale et traitement des suggestions.
- Recherche et importation administrateur depuis l’API iTunes, avec pistes et liens Apple Store.
- Signalement des commentaires et file de modération administrateur avec conservation de l’historique.
- Données de démonstration fictives ; l’application reste utilisable sans disponibilité des services musicaux externes.

## Technologies et architecture

- **Interface :** Blazor WebAssembly
- **API :** ASP.NET Core Minimal APIs
- **Données :** SQL Server et Entity Framework Core
- **Authentification :** OAuth 2.0 / OpenID Connect avec Keycloak
- **Orchestration :** .NET Aspire
- **Tests :** xUnit
- **CI :** GitHub Actions

| Projet | Responsabilité |
| --- | --- |
| `Albumotheque.AppHost` | Démarre SQL Server, Keycloak, l'API et le front-end |
| `Albumotheque.Web` | Hôte web Blazor et configuration OIDC fournie à l'exécution |
| `Albumotheque.Web.Client` | Interface Blazor WebAssembly |
| `Albumotheque.ApiService` | Endpoints REST, authentification JWT et règles métier |
| `Albumotheque.Infrastructure` | Modèle EF Core, migrations et données de démonstration |
| `Albumotheque.Core` | Entités métier |
| `Albumotheque.Contracts` | DTO partagés entre l'API et le client |
| `Albumotheque.Tests` | Tests unitaires et tests d'intégration Aspire |

## Prérequis

- .NET SDK 10
- Aspire CLI
- Docker Desktop (ou un moteur Docker compatible) démarré

SQL Server et Keycloak sont lancés comme conteneurs par Aspire. Le mode de développement actuel ne fournit pas de démarrage autonome sans Aspire.

## Lancer l'application

Depuis la racine du dépôt :

```powershell
dotnet restore Albumotheque.sln
aspire run --apphost Albumotheque.AppHost/Albumotheque.AppHost.csproj
```

Le tableau de bord Aspire affiche l'état des ressources et leurs adresses. L'interface utilise les ports de développement suivants :

- HTTPS : `https://localhost:7210`
- HTTP : `http://localhost:5260`

Les ports de l'API et de Keycloak sont dynamiques : utilisez les URLs affichées dans Aspire plutôt que de les supposer.

En environnement `Development`, l'API applique les migrations EF Core au démarrage. Le catalogue initial contient 15 albums, plusieurs artistes et genres, ainsi que trois albums mis en avant. Des notes, commentaires et suggestions fictifs sont ajoutés de manière idempotente ; ces interactions de démonstration n'appartiennent à aucun compte Keycloak réel.

Les volumes SQL Server et Keycloak sont persistants. Un arrêt normal d'Aspire les conserve. L'import du realm ne remplace pas un realm qui existe déjà ; pour préserver les comptes et les données, ne supprimez pas les volumes simplement pour réimporter la configuration.

## Keycloak et comptes de démonstration

Le realm `albumotheque`, ses rôles et ses clients sont définis dans `Albumotheque.AppHost/Keycloak/albumotheque-realm.json`. L'inscription est activée et le rôle `User` est attribué par défaut.

### Accès à la console d'administration

Aspire crée un compte administrateur local :

- **Nom d'utilisateur :** `admin`
- **Mot de passe :** généré et conservé dans les secrets locaux Aspire. Depuis la racine du dépôt, affichez-le localement avec :

```powershell
aspire secret get Parameters:keycloak-password
```

Ne copiez pas ce mot de passe dans le dépôt, dans une capture d'écran ou dans un ticket. L'adresse de la console est l'URL de la ressource Keycloak affichée dans le tableau de bord Aspire, suivie de `/admin/`.

### Créer un compte membre et un compte administrateur

Aucun compte applicatif avec mot de passe fixe n'est précréé ou publié dans ce dépôt. Pour préparer une démonstration locale, créez les comptes suivants et choisissez leurs mots de passe directement dans Keycloak :

| Compte à créer | Création | Rôle |
| --- | --- | --- |
| `demo-user` | Dans l'application, ouvrir `https://localhost:7210/authentication/register` et s'inscrire | `User` attribué par défaut |
| `demo-admin` | S'inscrire de la même façon, puis dans le realm `albumotheque`, ouvrir **Users**, sélectionner le compte, puis **Role mapping** et attribuer le rôle `Admin` | `User` et `Admin` |

Après attribution du rôle, déconnectez-vous puis reconnectez-vous afin que le nouveau rôle soit présent dans le jeton. L'espace d'administration est disponible à `/admin`.

Le client `albumotheque-web` doit recevoir les rôles du realm dans le jeton d'identité afin que l'interface affiche les liens réservés à l'administration. Pour un realm déjà existant, ouvrez **Clients → albumotheque-web → Client scopes → albumotheque-web-dedicated → Mappers** et ajoutez un mapper **User Realm Role** avec le nom de claim `realm_access.roles`, l'option **Add to ID token** activée et **Add to access token** désactivée. Le rôle `Admin` doit aussi être attribué au compte dans **Users → [compte] → Role mapping**. Déconnectez-vous puis reconnectez-vous après ces changements.

Si le realm existe déjà, les changements apportés au fichier d'import ne sont pas appliqués automatiquement. Vérifiez également dans la console les URI de redirection du client `albumotheque-web` (`http://localhost:5260/*` et `https://localhost:7210/*`) ainsi que la politique CSP qui autorise ces deux origines pour `frame-ancestors`.

## Base de données

En développement, Aspire lance SQL Server et fournit la chaîne de connexion à l'API. Les migrations sont appliquées automatiquement au démarrage de l'API. Aucun mot de passe SQL n'est nécessaire dans la configuration du dépôt.

## API

Les endpoints publics du catalogue sont sous `/api/albums` et `/api/genres`. Les interactions, le profil et les suggestions nécessitent un jeton Keycloak valide. Les endpoints `/api/admin/*` requièrent le rôle `Admin`.

En environnement de développement, le document OpenAPI est accessible sur l'API à `/openapi/v1.json` ; consultez Aspire pour connaître son port courant.

### Recherche et import iTunes

Depuis **Administration → Importer depuis iTunes**, un administrateur peut rechercher un album, consulter ses métadonnées et ses pistes, corriger les informations, puis l’importer. Le parcours d’une suggestion permet également de rechercher un album iTunes et d’accepter la suggestion avec l’import.

Toutes les requêtes vers l’API iTunes sont faites par le back-end. Les réponses de recherche sont mises en cache 15 minutes et les détails 6 heures ; un limiteur partagé entre les requêtes de l’instance respecte environ 20 requêtes par minute. Les appels ont un délai maximal de 10 secondes. L’identifiant de collection Apple et le lien Apple Store sont conservés en base, avec prévention des doublons par identifiant Apple ou par titre/artiste.

Les pochettes Apple restent référencées par leur URL CDN et ne sont ni téléchargées ni hébergées par Albumothèque. Elles ne sont affichées qu’avec le lien vers la page correspondante sur Apple Music/iTunes ; l’image locale de remplacement est utilisée si aucune pochette valide n’est disponible. Les données manquantes peuvent être corrigées avant importation, et le catalogue existant reste utilisable lorsque le service externe est indisponible.

Les endpoints d’administration iTunes sont `GET /api/admin/itunes/search`, `GET /api/admin/itunes/albums/{collectionId}`, `POST /api/admin/itunes/import` et `POST /api/admin/itunes/suggestions/{suggestionId}/import`. Ils exigent tous le rôle Keycloak `Admin`.

### Signalements et modération

Les utilisateurs authentifiés peuvent signaler une fois le commentaire d’un autre utilisateur. Les signalements sont conservés en base ; la file `/admin/reports` ne montre que les commentaires ayant des signalements en attente, regroupés par commentaire. Un administrateur peut conserver le commentaire (signalements classés) ou le supprimer (suppression logique, historique conservé). L’accès à la file et aux actions est protégé par le rôle `Admin`.

Les signalements personnels sont consultables sur `GET /api/profile/reports`. Les principaux endpoints de modération sont `GET /api/admin/reports`, `GET /api/admin/reports/{commentId}`, `POST /api/admin/reports/{commentId}/dismiss` et `POST /api/admin/reports/{commentId}/delete-comment`. La recherche de la page des albums mis en avant est faite côté API sur `GET /api/admin/albums/search?query=...&page=...&pageSize=...` ; l’ordre complet de la sélection est enregistré sur `PUT /api/admin/featured/order`.

## Tests

Les tests d'intégration démarrent SQL Server et Keycloak via Aspire ; Docker doit donc être disponible.

```powershell
dotnet test Albumotheque.sln
```

Le workflow GitHub Actions restaure, compile en `Release` et exécute la suite de tests sur les mises à jour de branches et les pull requests.

## Sécurité

- Les mots de passe des utilisateurs sont gérés par Keycloak et ne sont pas stockés dans la base Albumothèque.
- L'API dérive l'identifiant utilisateur du claim `sub` du jeton ; elle ne fait pas confiance à un identifiant fourni par le client.
- Les mots de passe, chaînes de connexion et autres secrets ne doivent jamais être ajoutés au dépôt. Utilisez les secrets Aspire ou des variables d'environnement locales.
