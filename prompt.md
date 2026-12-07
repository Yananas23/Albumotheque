# Projet : Albumothèque – Bibliothèque musicale virtuelle

## 1. Présentation du projet

Je souhaite développer une application web appelée **Albumothèque**, une bibliothèque virtuelle permettant aux utilisateurs de découvrir des albums musicaux, de consulter les dernières sorties et de constituer leur propre collection musicale.

L'application doit proposer une expérience moderne, intuitive et agréable, inspirée des plateformes de découverte musicale et des bibliothèques d'albums.

L'objectif est de permettre aux visiteurs de découvrir de nouveaux albums, tandis que les utilisateurs inscrits pourront interagir avec les albums en les ajoutant à leurs favoris, en les notant et en laissant des commentaires.

Les utilisateurs pourront également proposer de nouveaux albums afin d'enrichir la bibliothèque.

Un espace d'administration permettra de gérer les commentaires, de valider les suggestions d'albums et de mettre en avant certaines sorties sur la page d'accueil.

L'application doit ressembler à un véritable produit fini et non à un simple exercice de CRUD.

---

## 2. Technologies obligatoires

Le projet doit respecter les contraintes techniques suivantes :

- **Front-end :** Blazor.
- **Back-end :** ASP.NET Core Web API.
- **Base de données :** SQL Server.
- **Accès aux données :** Entity Framework Core.
- **Authentification et autorisations :** OAuth 2.0 / OpenID Connect avec Keycloak.
- **Orchestration :** .NET Aspire.
- **Intégration continue :** GitHub Actions.
- **Dépôt :** GitHub public.

Utiliser C# et respecter les bonnes pratiques de développement :

- Séparation des responsabilités.
- Injection de dépendances.
- Architecture claire et maintenable.
- Validation des données côté serveur.
- Gestion cohérente des erreurs.
- Protection des endpoints sensibles.
- Utilisation de DTO pour les échanges entre le front-end et le back-end.
- Éviter la duplication de code.
- Utiliser async/await pour les opérations asynchrones.

MudBlazor peut être utilisé pour construire une interface moderne et responsive.

---

## 3. Fonctionnalités publiques

### 3.1 Page d'accueil

La page d'accueil doit être accessible à tous, même sans compte.

Elle doit présenter plusieurs sections :

**Albums mis en avant**

Une section principale mettant en valeur les albums sélectionnés par les administrateurs.

Cette section doit être visuellement importante, avec une grande pochette d'album et ses informations principales.

**Dernières sorties**

Afficher les albums récemment ajoutés ou sortis.

Pour chaque album :
- Pochette.
- Titre.
- Nom de l'artiste.
- Date de sortie.
- Genre musical.

**Albums populaires**

Afficher les albums ayant reçu les meilleures notes ou suscitant le plus d'intérêt auprès des utilisateurs.

Chaque album doit être présenté sous forme de carte visuelle cliquable permettant d'accéder à sa page détaillée.

Prévoir une navigation simple avec :
- Accueil.
- Découvrir.
- Connexion.
- Inscription.

Lorsque l'utilisateur est connecté, remplacer les liens de connexion et d'inscription par un accès à son profil et une possibilité de se déconnecter.

### 3.2 Catalogue des albums

Créer une page permettant de consulter l'ensemble des albums disponibles.

Fonctionnalités souhaitées :

- Afficher les albums sous forme de grille.
- Rechercher un album par son titre.
- Rechercher un album par artiste.
- Filtrer par genre musical.
- Trier par date de sortie.
- Trier par note moyenne.
- Consulter les albums les plus populaires.

Prévoir une pagination pour éviter de charger tous les albums en même temps.

### 3.3 Détail d'un album

Chaque album doit disposer de sa propre page détaillée.

Informations à afficher :

- Pochette de l'album.
- Titre.
- Artiste.
- Date de sortie.
- Genre musical.
- Description.
- Liste des pistes si disponible.
- Durée totale si disponible.
- Note moyenne attribuée par les utilisateurs.
- Nombre de notes reçues.

La page doit également afficher les commentaires des utilisateurs.

Les visiteurs non connectés peuvent consulter les informations et les commentaires, mais ne peuvent pas interagir avec l'album.

Les utilisateurs connectés doivent pouvoir :
- Ajouter l'album à leurs favoris.
- Retirer l'album de leurs favoris.
- Attribuer une note.
- Publier un commentaire.

Si l'utilisateur a déjà noté l'album, afficher sa note actuelle et lui permettre de la modifier.

---

## 4. Fonctionnalités pour les utilisateurs authentifiés

L'authentification doit être gérée par Keycloak avec OpenID Connect.

Un utilisateur connecté doit pouvoir accéder aux fonctionnalités suivantes.

### 4.1 Gestion des favoris

- Ajouter un album à ses favoris.
- Retirer un album de ses favoris.
- Consulter sa liste personnelle de favoris depuis son profil.

Un utilisateur ne doit pouvoir gérer que ses propres favoris.

Empêcher les doublons : un même album ne peut apparaître qu'une seule fois dans les favoris d'un utilisateur.

### 4.2 Notation des albums

- Attribuer une note à un album sur une échelle de 1 à 5 étoiles.
- Modifier sa note.
- Consulter la note moyenne de l'album.
- Consulter le nombre de notes reçues.

Un utilisateur ne peut avoir qu'une seule note par album.

Une nouvelle notation doit remplacer la précédente.

Calculer la moyenne des notes côté back-end.

### 4.3 Commentaires

- Publier un commentaire sur un album.
- Consulter les commentaires des autres utilisateurs.
- Modifier ses propres commentaires.
- Supprimer ses propres commentaires.

Chaque commentaire doit contenir :
- Le contenu.
- L'auteur.
- La date de publication.
- La date de modification.
- L'album concerné.

Prévoir une validation des commentaires côté serveur, notamment pour éviter les contenus vides ou trop longs.

Un utilisateur ne peut modifier ou supprimer que ses propres commentaires.

Un administrateur peut supprimer tous les commentaires.

### 4.4 Page profil utilisateur

Créer une page « Mon profil » accessible uniquement aux utilisateurs authentifiés.

Cette page doit servir de centre personnel pour chaque membre.

Elle doit comporter plusieurs sections.

**Informations personnelles**

Afficher :
- Nom d'utilisateur.
- Adresse e-mail si disponible dans les informations autorisées de Keycloak.
- Informations du compte.

Les informations d'identité doivent provenir de Keycloak.

**Mes favoris**

Afficher tous les albums ajoutés aux favoris.

Permettre de consulter directement leur page détaillée et de les retirer des favoris.

**Mes notes**

Afficher les albums notés par l'utilisateur et les notes attribuées.

Permettre de modifier une note directement depuis cette section ou depuis la page de l'album.

**Mes commentaires**

Afficher l'historique des commentaires publiés.

Pour chaque commentaire, afficher :
- L'album concerné.
- Le contenu du commentaire.
- La date de publication.
- Un lien vers l'album.

Permettre de modifier ou supprimer ses propres commentaires.

**Mes suggestions**

Afficher toutes les propositions d'albums soumises par l'utilisateur.

Pour chaque suggestion, afficher :
- Le titre de l'album.
- L'artiste.
- La pochette.
- La date de proposition.
- Le statut de traitement.

Utiliser des indicateurs visuels pour les différents statuts :
- En attente.
- Acceptée.
- Refusée.

Si une suggestion est refusée, afficher le motif de refus communiqué par l'administrateur.

---

## 5. Système de suggestion d'albums

L'application doit permettre aux utilisateurs authentifiés de proposer l'ajout de nouveaux albums à la bibliothèque.

Cette fonctionnalité doit être accessible depuis la page profil.

### 5.1 Formulaire de suggestion

Créer un formulaire permettant de renseigner :

- Titre de l'album.
- Nom de l'artiste.
- Date de sortie.
- Genre musical.
- URL de la pochette.
- Description facultative.

Prévoir une validation des informations côté front-end et côté back-end.

L'utilisateur doit pouvoir consulter ses suggestions et leur statut de traitement depuis son profil.

Un utilisateur ne peut consulter que ses propres suggestions.

Il ne peut pas modifier le statut d'une suggestion.

### 5.2 Statuts des suggestions

Chaque suggestion doit posséder un statut parmi les suivants :

- Pending : en attente de validation.
- Accepted : acceptée.
- Rejected : refusée.

Une suggestion doit être créée avec le statut Pending par défaut.

### 5.3 Traitement des suggestions par l'administrateur

Lorsqu'une suggestion est acceptée :
- Vérifier si l'album existe déjà dans la bibliothèque.
- Créer l'artiste s'il n'existe pas.
- Créer le genre s'il n'existe pas, si nécessaire.
- Créer l'album dans la bibliothèque.
- Modifier le statut de la suggestion en Accepted.
- Enregistrer la date de traitement.

L'ensemble de ces opérations doit être réalisé dans une transaction pour éviter les incohérences.

Lorsqu'une suggestion est refusée :
- Modifier son statut en Rejected.
- Permettre à l'administrateur d'ajouter un motif de refus.
- Enregistrer la date de traitement.

Les suggestions doivent rester enregistrées dans la base de données après leur traitement afin de conserver un historique.

---

## 6. Fonctionnalités administrateur

L'application doit disposer de deux rôles différents :

- **User :** utilisateur classique.
- **Admin :** administrateur.

Les rôles doivent être gérés par Keycloak et vérifiés côté back-end.

Créer un espace d'administration accessible uniquement aux utilisateurs possédant le rôle Admin.

### 6.1 Gestion des commentaires

L'administrateur doit pouvoir :

- Consulter les commentaires de tous les utilisateurs.
- Rechercher un commentaire.
- Filtrer les commentaires par album.
- Consulter l'auteur et l'album concerné.
- Consulter la date de publication.
- Supprimer n'importe quel commentaire.

Prévoir une confirmation avant toute suppression.

### 6.2 Gestion des albums mis en avant

L'administrateur doit pouvoir :

- Consulter les albums disponibles.
- Mettre un album en avant sur la page d'accueil.
- Retirer un album de la sélection.
- Consulter la liste des albums actuellement mis en avant.
- Modifier éventuellement l'ordre d'affichage.

Prévoir une limite raisonnable d'albums mis en avant afin de conserver une page d'accueil lisible.

Si nécessaire, utiliser une entité FeaturedAlbum plutôt qu'un simple booléen dans Album.

### 6.3 Gestion des suggestions

Créer une section dédiée aux suggestions d'albums.

L'administrateur doit pouvoir :

- Consulter toutes les suggestions.
- Filtrer les suggestions selon leur statut.
- Voir les informations de l'album proposé.
- Identifier l'utilisateur ayant soumis la suggestion.
- Accepter une suggestion.
- Refuser une suggestion.
- Ajouter un motif de refus.
- Consulter la date de proposition et de traitement.

Une suggestion ne doit pas pouvoir être traitée plusieurs fois.

Seul un administrateur peut accepter ou refuser une suggestion.

### 6.4 Tableau de bord administrateur

Créer un tableau de bord présentant quelques statistiques :

- Nombre total d'albums.
- Nombre d'utilisateurs inscrits, si cette information est accessible.
- Nombre total de commentaires.
- Nombre de commentaires à modérer.
- Nombre d'albums mis en avant.
- Nombre de suggestions en attente.

Le tableau de bord doit permettre d'accéder rapidement aux différentes sections d'administration.

---

## 7. Modèle de données

Utiliser Entity Framework Core pour créer une base de données relationnelle.

Le modèle doit contenir au minimum les entités suivantes.

### Album

- Id
- Title
- ArtistId
- ReleaseDate
- CoverUrl
- Description
- GenreId
- CreatedAt

### Artist

- Id
- Name
- Biography
- ImageUrl

### Genre

- Id
- Name

### Favorite

- Id
- UserId
- AlbumId
- CreatedAt

### Rating

- Id
- UserId
- AlbumId
- Value
- CreatedAt
- UpdatedAt

### Comment

- Id
- UserId
- AlbumId
- Content
- CreatedAt
- UpdatedAt

### AlbumSuggestion

- Id
- UserId
- Title
- ArtistName
- ReleaseDate
- GenreId (facultatif)
- CoverUrl
- Description
- Status
- AdminComment
- CreatedAt
- ReviewedAt

### FeaturedAlbum

- Id
- AlbumId
- Position
- FeaturedAt

Les relations doivent être correctement définies :

- Un artiste peut avoir plusieurs albums.
- Un genre peut être associé à plusieurs albums.
- Un album peut avoir plusieurs favoris.
- Un utilisateur peut avoir plusieurs favoris.
- Un album peut recevoir plusieurs notes.
- Un utilisateur peut noter plusieurs albums, mais une seule fois chaque album.
- Un album peut recevoir plusieurs commentaires.
- Un utilisateur peut publier plusieurs commentaires.
- Un utilisateur peut proposer plusieurs albums.
- Un album peut être associé à une mise en avant.

Les utilisateurs sont gérés par Keycloak.

Ne pas stocker les mots de passe dans la base de données de l'application.

Utiliser l'identifiant stable fourni par Keycloak (claim `sub`) pour associer les favoris, notes, commentaires et suggestions à un utilisateur.

Ajouter les contraintes d'unicité nécessaires, notamment :
- UserId + AlbumId pour les favoris.
- UserId + AlbumId pour les notes.
- AlbumId pour les mises en avant si un album ne peut être mis en avant qu'une fois.

Prévoir des clés étrangères, des index et des règles de suppression cohérentes.

---

## 8. API REST

Exposer des endpoints REST dans le back-end ASP.NET Core.

Prévoir notamment les endpoints suivants.

### Albums

- GET /api/albums
- GET /api/albums/{id}
- GET /api/albums/latest
- GET /api/albums/featured
- GET /api/albums/popular
- GET /api/albums/search

### Favoris

- GET /api/favorites
- POST /api/favorites/{albumId}
- DELETE /api/favorites/{albumId}

### Notes

- GET /api/albums/{albumId}/ratings
- POST /api/albums/{albumId}/ratings
- PUT /api/albums/{albumId}/ratings
- GET /api/albums/{albumId}/ratings/me

### Commentaires

- GET /api/albums/{albumId}/comments
- POST /api/albums/{albumId}/comments
- PUT /api/comments/{id}
- DELETE /api/comments/{id}
- GET /api/profile/comments

### Profil

- GET /api/profile
- GET /api/profile/favorites
- GET /api/profile/ratings
- GET /api/profile/comments
- GET /api/profile/suggestions

### Suggestions

- POST /api/suggestions
- GET /api/suggestions/me

### Administration

- GET /api/admin/comments
- DELETE /api/admin/comments/{id}
- GET /api/admin/statistics
- GET /api/admin/featured
- POST /api/admin/featured/{albumId}
- DELETE /api/admin/featured/{albumId}
- GET /api/admin/suggestions
- POST /api/admin/suggestions/{id}/accept
- POST /api/admin/suggestions/{id}/reject

Les endpoints de consultation publique doivent être accessibles sans authentification.

Les endpoints de favoris, de notation et de commentaires doivent être protégés.

Les endpoints de suggestions doivent être réservés aux utilisateurs authentifiés.

Les endpoints d'administration doivent être accessibles uniquement au rôle Admin.

Attention : les autorisations doivent être vérifiées dans l'API, et pas uniquement dans Blazor.

Ne jamais faire confiance à un UserId fourni par le front-end. Récupérer l'identifiant de l'utilisateur connecté depuis les claims du token.

---

## 9. Interface utilisateur et direction artistique

Je souhaite une interface moderne, élégante et immersive autour de l'univers musical.

L'identité visuelle doit être sombre, avec une association de lavande et de vert sapin.

**Palette de couleurs :**

- Fond principal : noir charbon (#17151B).
- Fond secondaire : gris violet sombre (#292333).
- Couleur principale : lavande (#B9A5D5).
- Couleur secondaire : vert sapin (#47765B).
- Texte principal : blanc cassé (#F5F1F7).
- Texte secondaire : gris doux.

Ne pas utiliser de bleu, de cyan ou de dégradés bleus.

**Utilisation des couleurs :**

- Le lavande doit être utilisé pour les boutons principaux, les éléments interactifs et les éléments sélectionnés.
- Le vert sapin doit être utilisé avec parcimonie pour les accents secondaires et les indicateurs positifs.
- Les fonds doivent rester sombres et sobres.
- Les statuts doivent être facilement identifiables.

**Style général :**

- Design sombre (dark mode).
- Pochettes d'albums mises en valeur.
- Cartes avec coins légèrement arrondis.
- Animations discrètes au survol.
- Navigation claire.
- Interface responsive pour ordinateur, tablette et mobile.
- Typographie élégante et lisible.
- Espacements cohérents.
- États de chargement et messages d'erreur soignés.
- Confirmations pour les actions sensibles.

L'accueil doit avoir un aspect éditorial et immersif, avec une grande section présentant un album mis en avant.

Éviter une interface qui ressemble à un simple tableau de gestion CRUD.

Les pages d'administration peuvent être plus fonctionnelles, tout en conservant la même identité visuelle.

---

## 10. Organisation des pages Blazor

Prévoir au minimum les pages suivantes :

### Pages publiques

- `/` : Accueil.
- `/albums` : Catalogue.
- `/albums/{id}` : Détail d'un album.
- `/login` : Connexion si une page personnalisée est nécessaire.
- `/register` : Inscription si une page personnalisée est nécessaire.

### Pages utilisateurs

- `/profile` : Profil personnel.
- `/profile/favorites` : Favoris.
- `/profile/suggestions` : Historique des suggestions.

### Pages administrateur

- `/admin` : Tableau de bord.
- `/admin/comments` : Modération.
- `/admin/featured` : Gestion des albums mis en avant.
- `/admin/suggestions` : Gestion des suggestions.

Prévoir des composants Blazor réutilisables :
- AlbumCard.
- AlbumGrid.
- FeaturedAlbum.
- RatingStars.
- CommentList.
- CommentForm.
- SuggestionForm.
- NavigationBar.
- Footer.

Protéger les routes en fonction de l'authentification et des rôles.

---

## 11. Données de démonstration

Prévoir un système de données initiales (seed) pour rendre l'application immédiatement démontrable.

Créer plusieurs artistes, genres et albums.

Prévoir :
- Au moins 15 albums.
- Plusieurs genres musicaux.
- Plusieurs artistes.
- Des albums mis en avant.
- Des commentaires et notes de démonstration si possible.
- Quelques suggestions en attente pour la démonstration administrative.

Utiliser des données musicales réelles lorsque les informations et les images sont disponibles légalement, ou des données fictives cohérentes.

Les pochettes doivent être affichées correctement.

Utiliser des URL d'images valides ou des images locales.

Ne pas dépendre d'une API musicale externe pour que l'application puisse fonctionner.

---

## 12. Architecture du projet

Organiser la solution de manière propre et compréhensible.

Proposition d'organisation :

- Albumotheque.AppHost : orchestration Aspire.
- Albumotheque.ServiceDefaults : configurations communes Aspire.
- Albumotheque.Api : API ASP.NET Core.
- Albumotheque.Web : application Blazor.
- Albumotheque.Infrastructure : accès aux données et Entity Framework Core.
- Albumotheque.Core : entités et logique métier.

Adapter cette organisation si nécessaire, sans complexifier inutilement le projet.

Keycloak doit également être intégré à l'orchestration Aspire si possible.

SQL Server doit être intégré à l'environnement de développement.

Utiliser l'injection de dépendances pour connecter les différents projets.

Ne pas placer la logique métier directement dans les composants Blazor ou dans les contrôleurs API.

---

## 13. Authentification et sécurité

Utiliser Keycloak pour gérer l'authentification avec OpenID Connect et OAuth 2.0.

Prévoir deux rôles :

- User.
- Admin.

Configurer correctement :
- Le client Keycloak.
- Les rôles.
- Les claims.
- La validation des tokens JWT dans l'API.
- L'authentification dans Blazor.
- Les autorisations côté API.

Vérifier que les rôles Keycloak sont correctement transformés en claims exploitables par ASP.NET Core.

Un utilisateur ne doit jamais pouvoir accéder aux données personnelles d'un autre utilisateur.

Les utilisateurs ne doivent pas pouvoir :
- Modifier les favoris d'un autre utilisateur.
- Modifier les notes d'un autre utilisateur.
- Modifier ou supprimer les commentaires d'un autre utilisateur.
- Consulter les suggestions privées d'un autre utilisateur.
- Accepter ou refuser des suggestions.

Seuls les administrateurs peuvent effectuer les opérations de modération et de gestion des albums mis en avant.

---

## 14. Intégration continue et documentation

Créer un workflow GitHub Actions permettant au minimum :

- De restaurer les dépendances.
- De compiler la solution.
- D'exécuter les tests automatisés lorsqu'ils existent.

Créer un README.md à la racine contenant :

- Présentation du projet.
- Fonctionnalités.
- Technologies utilisées.
- Prérequis.
- Configuration de Keycloak.
- Configuration de la base de données.
- Instructions pour lancer l'application avec Aspire.
- Configuration des comptes de démonstration.
- Instructions pour lancer l'application sans Docker si nécessaire.

Ne jamais publier de mots de passe ou de secrets dans le dépôt.

Utiliser les secrets utilisateur .NET, les variables d'environnement ou les secrets GitHub Actions.

---

## 15. Tests et qualité

Même si les tests ne sont pas obligatoires, prévoir une structure permettant de les ajouter facilement.

Tester en priorité :
- La création d'un album.
- L'ajout et la suppression de favoris.
- La création et la modification d'une note.
- La création et la suppression d'un commentaire.
- La création d'une suggestion.
- L'acceptation et le refus d'une suggestion.
- Les autorisations liées aux rôles.
- L'impossibilité d'accéder aux données d'un autre utilisateur.

Utiliser xUnit ou TUnit selon les besoins.

---

## 16. Méthode de développement demandée

Je souhaite développer ce projet progressivement.

Je suis étudiant en informatique. Je maîtrise plutôt bien l'algorithmie et le développement, mais j'ai besoin que les choix d'architecture et les concepts plus complexes soient expliqués clairement.

**Avant de commencer à coder :**

1. Analyse les besoins et les contraintes.
2. Analyse les éventuels fichiers et projets déjà présents dans le dépôt.
3. Propose une architecture détaillée.
4. Présente le modèle de données et les relations entre les entités.
5. Présente les pages Blazor nécessaires.
6. Présente les endpoints REST.
7. Explique comment Keycloak et les rôles seront intégrés.
8. Propose un ordre de développement logique.

Ne commence pas à coder avant de m'avoir présenté cette analyse.

**Ensuite, développe le projet étape par étape.**

À chaque étape :

- Explique brièvement ce qui est réalisé.
- Indique les fichiers créés ou modifiés.
- Fournis du code complet et fonctionnel.
- Explique les parties importantes du code.
- Respecte les conventions C# et .NET.
- Vérifie que le code compile avant de passer à l'étape suivante.
- Évite les abstractions inutiles et les surcouches architecturales.
- Privilégie un code compréhensible et maintenable.
- Ne modifie pas inutilement le code déjà fonctionnel.

Si le dépôt contient déjà du code issu du TP Aspire, commence par analyser l'existant et réutilise autant que possible le travail déjà effectué.

Ne génère pas toute l'application en une seule fois.

Ne laisse pas de fonctionnalités simulées ou de boutons sans action réelle dans la version finale.

Si une fonctionnalité est trop complexe à intégrer immédiatement, explique-le et propose une étape intermédiaire.

---

## 17. Objectif final et contraintes universitaires

Le résultat final doit impérativement respecter toutes les contraintes du projet universitaire :

- Au moins deux rôles différents.
- Au moins quatre pages différentes.
- Des pages publiques.
- Des pages accessibles uniquement aux utilisateurs authentifiés.
- Des pages accessibles uniquement aux administrateurs.
- Au moins quatre tables liées dans la base de données.
- Des endpoints REST publics et protégés.
- Entity Framework Core.
- OAuth 2.0 / OpenID Connect avec Keycloak.
- Orchestration Aspire.
- Intégration continue avec GitHub Actions.
- Dépôt GitHub public.
- README.md complet.

L'application doit être suffisamment aboutie pour une présentation de 10 minutes comprenant :

- 5 minutes de présentation du besoin et de la valeur apportée.
- 5 minutes de démonstration d'un scénario utilisateur cohérent.

**Priorité absolue : construire une application fonctionnelle, cohérente, esthétique et maintenable, sans sacrifier les contraintes techniques du projet universitaire.**