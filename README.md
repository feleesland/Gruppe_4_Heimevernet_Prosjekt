# Kriseberedskap – ressurs- og behovsportal for Totalforsvaret

Dette er gruppe 4 sin løsning for tredje semester prosjektet i IS-20x ved UiA.

Prosjektet går ut på å utvikle en webbasert løsning for støtte til kriseberedskap og samhandling i Totalforsvaret.

Løsningen skal bidra til å koble behov fra offentlige aktører med tilgjengelige ressurser fra innbyggere, frivillige organisasjoner og næringsliv ved større hendelser eller kriser.

#### Forfattere

Gruppe 4 består av følgende medlemmer:

| Brukernavn | Navn | 
|---------|--------|
| Han-cmd-s | Hans Georg Hjelmeland |
| chrisb248 | Christian W. Bjåland |
| RedBlackAka | Peter Eikenes |
| Astridesk | Astrid E. Skadberg |
| feleesland | Filip Emil Leesland |
| alim-25 | Ali Mirzaei |

(Ali avmeldte seg før Wiseflow-innleveringen)

## Kjør applikasjonen på lokal maskin

Verifisert på Windows og macOS.

### Installer påkrevd programvare
* Git
  * Last ned fra [git-scm.com](https://git-scm.com/install/)
* .NET 10 SDK
  * Last ned fra [dotnet.microsoft.com](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
  * Kontroller at .NET 10.x.x er installert med PowerShell på Windows eller Terminal på macOS:
  ```
  dotnet --version
  ```
  
* Docker Desktop
  * Last ned fra [docker.com](https://www.docker.com/products/docker-desktop/)
  * Start Docker Desktop etter installasjonen.
  * Kontroller at Docker kjører:
  ```
  docker --version
  docker ps
   ```

### Klon repositoryet

Naviger til ønsket mappe og klon repositoriet: 
```
git clone https://github.com/feleesland/Gruppe_4_Heimevernet_Prosjekt.git
```

Naviger til den nye mappen og kontroller at repositoryet ble klonet, mappen skal innholde blant annet:
```
cd Gruppe_4_Heimevernet_Prosjekt
```

```
Heimevernet_Prosjekt.slnx
Heimevernet_Prosjekt.AppHost
Heimevernet_Prosjekt
```

### Gjenopprett prosjektet
Dette laster ned nødvendige NuGet-pakker og Aspire-avhengigheter.
Kjør dette fra roten av repositoriet:
```
dotnet restore
```

### Start applikasjonen med Aspire
Kjør følgende kommando for å starte AppHost-prosjektet, gjerne i en IDE som Visual Studio:
```
dotnet run --project ./Heimevernet_Prosjekt.AppHost/Heimevernet_Prosjekt.AppHost.csproj
```
Ved oppstart vil Aspire:
1. Starte MariaDB i en Docker-container.
2. Opprette databasen heimevernetdb i containeren.
3. Starte applikasjonen.
4. Automatisk kjøre database-migreringer.
5. Starte Aspire Dashboard på https://localhost:17079.
Første oppstart kan ta litt tid fordi Docker må laste ned MariaDB-imaget.

For å åpne Aspire-dashboardet, Ctrl+klikk/Cmd+klikk på "Dashboard" som dukker opp i PowerShell/Terminal vinduet. Man kan også klippe og lime inn lenken ovenfor i en nettleser.

### Stoppe applikasjonen
Trykk Ctrl+C/Cmd+C i PowerShell eller Terminal-vinduet der Aspire kjører.

MariaDB-containeren kan fortsatt finnes i Docker etterpå fordi prosjektet bruker et persistent data volume. Dette gjør at databasedata beholdes ved neste oppstart.
Se kjørende containere med:
```
docker ps
```


## Drift
Applikasjonen vår kjøres på .NET 10 og gjennom .NET Aspire for oppstart og sammenkobling av nettløsningen og databasen. 
Docker må være startet ved lokal kjøring, ettersom at MariaDB kjøres i en container.  

Heimevernet_Prosjekt.AppHost: her blir prosjektet startet og status, logg, og lenker til nettsiden vises gjennom Aspire-dashbordet. 

Vi bruker Docker-volum for å kjøre databasen vår, det vil si at data blir bevart selv om vi starter containeren på nytt igjen. I tillegg gjør Entity Framework Core-migrering sørge for oppdatering av databasen ved start av applikasjon. Testkontoer og testressurser blir også opprettet og lagt til i utviklingsmiljøet vårt. 
E-post blir skrevet til loggen når en kjører applikasjonen lokal. Utenfor utviklingsmiljøet vårt er SendGrid satt opp som e-post tjenestem og krever ein API-nøkkel. 
Produksjonsutrulling og rutiner for sikkerhetskopiering er ikke dokumentert i grunnlaget som nå er gjennomgått. Et Docker-volum erstatter ikke en sikkerhetskopiering. 

## Testbrukere
I prosjektet eksisterer det tre roller som er opprettet i utviklingsmiljøet: Administrator, Bruker og Operatør.
Disse kan logges inn med brukernavn og passordet nedenfor, eller det kan opprettes nye brukere ved å klikke på "Registrer bruker". 

### Testkontoene har følgende brukernavn og passord:

**Administrator:** admin@Test.Local

**Operatør:** operator@Test.local

**Bruker:** user@Test.local

**Felles passord:** test123

## Navigasjonslogikk

- Logg inn eller registrer ny bruker. Ny bruker får rollen Bruker (ressursleverandør) som standard. Når ny bruker registreres, må e-posten bekreftes. Dette gjøres ved å gå til Console Logs i Aspire-dashbordet. Finn og klikk på lenken under linjen "info: Heimevernet_Prosjekt.Services.ConsoleEmailSender[0]".
- Alle innloggede brukere kan se offentlige varsler om hendelser. Hendelsen markeres også på kartet.
- Alle innloggede brukere har tilgang til **Min side**, hvor telefonnummer kan redigeres og kontoen kan slettes. Administratorkontoer må slettes av en annen administrator.

Som Bruker:
- Naviger til **Ressursoversikt** for å se egne ressurser.
- Opprett ny ressurs, og rediger eller slett egne ressurser.
- rediger/endre egne ressurser og sletting av egne ressurser.
- Naviger til **Kart** for å se ressursen. Klikk på ressursen for å se detaljer i sidepanelet som åpnes til venstre.
- Naviger til **Mine forespørsler** for å svare på forespørsler om bruk av en registrert ressurs, med detaljer om henting eller levering.

Som Operatør:
- Naviger til **Behov** og klikk på **Meld behov** for å opprette et nytt behov, enten akutt eller planlagt.
- Operatøren kan velge å offentliggjøre et behov som varsel. Varselet vises for alle som har nettsiden åpen, også uten innlogging.
- Klikk på **Behov** igjen for å se behovene du har opprettet i listen. Du kan også slette behov, både akutte og planlagte.
- Klikk på **Kart** for å se behovet på kartet, og klikk på behov-markøren for å se info om den i sidepanelet. Behov kan også opprettes direkte fra kartet. 
- I **Oversikt** ser man en liste med behovene som er opprettet rangert etter hastegrad, med status øverst.
- Operatøren loggfører tilbakeleverte ressurser.
- Operatører kan se alle ressurser, men ikke endre dem.

Som Administrator:
- Administrator kan se alle ressurser og behov, og kan redigere eller slette dem. 
- Administrator kan også tildele roller til brukere. Dette gjøres ved å navigere til **Oversikt** og klikke på **Brukere** over behovstatus feltet.
- Administrator kan få varsler fra operatører om feil angående ressurser.
- Administrator har ekstra informasjon på oversiktssiden **Oversikt** som henviser til **Brukere** hvor Admin kan redigere roller til forskjellige brukere, samt **Ressurstyper** hvor Admin kan legge til nye ressurstyper

## Funksjonaliteter som er utviklet

#### Bruker- og rollehåndtering
- Registrering av ny bruker med e-postbekreftelse
- Rollebasert tilgangsstyring med rollene Administrator, Operatør og Bruker
- Administrasjon av brukere og roller for administratorer

#### Ressursadministrasjon
- Opprette, redigere og slette ressurser
- Opplasting og visning av informasjon knyttet til ressurser
- Ressursleverandører kan kun se egne ressurser
- Operatører og administratorer kan se alle ressurser

#### Behovshåndtering
- Operatører kan opprette, redigere og slette behov
- Operatører kan tildele ressurser til behov
- Prioritering av behov basert på hastegrad
- Oversikt over aktive og tidlige behov
- Oppfølging av behov

#### Kartbasert visning
- Visning av ressurser og behov på interaktive kart ved hjelp av Leaflet og OpenStreetMap
- Opprettelse av behov og ressurs direkte fra kartet
- Filtrering av ressurser og behov basert på geografisk område
- Visning av detaljer om ressurser og behov gjennom sidepanel ved klikk av markør
- Adresse- og stedsøk ved hjelp av Kartverkets tjenester

#### Oversikt
- Samlet oversikt over registrerte behov
- Rangering av behov etter status og hastegrad
- Oversikt over tilgjengelige ressurser og deres status
- 

#### Varsling og kommunikasjon
- Ressursleverandør vil få varsel om å bruke deres ressurs
- Operatør kan sende varsel om områder som bør unngås som vises for alle som er på nettsiden
- Varsling til administrator om feil anngående ressurser

#### Datalagring og historikk
- Lagring av data i MariaDB
- Automatisk databaseoppdatering gjennom Entity Framework Core-migreringer
- Bevaring av historikk gjennom soft delete for ressurser og behov
- Vedvarende lagring gjennom Docker-volumer


## System arkitektur
### Oversikt
![Diagram](https://i.imgur.com/DNMOA2Q.png)

### Komponent & Bruk
**Views og viewmodels:** Razor-visning presentere nettsidene. Viewmodels flytter og sjekker skjemaopplysning. Bootstrap og CSS gjør det mulig for visning på forskjellige skjermstørrelser.  
**Controllers:** Tar i mot forespørsler, behandler brukerhandling, og velger hvilken visning og svar må returneres.  

**Repository og database:**	Repositories samler datatilgang, Entity Framework Core leser og lagrer data i MariaDB-databasen vår gjennom HeimevernetDbContext.  
**Innlogging og tilgang:** ASP.NET Core Identity ta seg av brukerkontoer og innlogging. Roller og autorisasjonsregler styrer tilgangen.  
**Kart og tjenester:** Leaflet tegner kartet i nettleseren, og kartbildene hentes fra OpenStreetMap. Kartverkets tjenester brukes til søk på adresser og steder. E-post sendes med SendGrid (Twilio). 

En typisk forespørsel går fra viewet som vises i nettleseren til en controller, og deretter til databasen. Controlleren sender den nødvendige dataen til visning, for eksempel JSON, kartmarkører, eller ressursdata.
Autorisasjonshandtereren gir administratorer og brukere tilgang til ressurser. Administratorer har full tilgang, men brukere har kun tilgang til egne ressurser. Operatører får kun lesetilgang til ressurser, men full tilgang til behov. Ressurs og ressursbehov følger en logisk sletting; de blir skjult ved databasefilter og ikke-personlige informasjon blir ivaretatt i databasen. 

### Prosjekter
**Heimevernet_Prosjekt:** selve webapplikasjonen. Inneholder controllers, views, modeller, repositories, Identity, migreringer og tjenester.  
**Heimevernet_Prosjekt.AppHost:** Aspire-orchestrator. Oppretter MariaDB-ressursen mariadb, databasen heimevernetdb og kobler databasen til webappen.  
**Heimevernet_Prosjekt.ServiceDefaults:** felles Aspire-oppsett for health checks, service discovery, HTTP-resiliens og OpenTelemetry.  
**Heimevernet_Prosjekt.Tests:** 38 Unit-tester for controllerlogikk og sikkerhetsregler.  

## Sikkerhet

### Roller og tilgangsstyring
Applikasjonen har tre roller: Administrator, Operatør og Bruker. ASP.NET Core Identity håndterer brukerkontoer, innlogging og roller. Tilgangen styres av ressursbasert autorisasjon:

| Rolle | Ressurser | Behov |
|---|---|---|
| Administrator | Full tilgang | Full tilgang |
| Operatør | Kun lesetilgang | Full tilgang |
| Bruker | Full tilgang til egne ressurser | – |

Admin-funksjoner, som brukeradministrasjon og rolletildeling, krever administratorrollen. Utlogging krever at man er innlogget.

### Beskyttelse mot vanlige angrep
* **CSRF:** Alle POST-metoder i alle controllere har `[ValidateAntiForgeryToken]`. En automatisk test feiler hvis noen legger til en POST-metode uten token.
* **Open redirect:** Etter innlogging brukes bare lokale `returnUrl`. Eksterne eller manipulerte URL-er sender brukeren til hjemmesiden.
* **Kartlegging av brukere:** Ukjent bruker, feil passord og låst konto gir samme generelle feilmelding, slik at ingen kan finne ut hvilke e-postadresser som er registrert.
* **Brute force:** Kontoen låses i 5 minutter etter 10 mislykkede innloggingsforsøk (ASP.NET Core Identity). Av sikkerhetshensyn vises det ingen egen melding om at kontoen er låst; brukeren får samme generelle feilmelding som ved feil passord.
* **E-postbekreftelse:** Nye brukere må bekrefte e-postadressen sin før de får logget inn.

### Data og hemmeligheter
* **Soft delete:** Ressurser og behov slettes aldri permanent, men skjules fra vanlige spørringer. Historikken beholdes.
* **Secrets:** SendGrid-nøkkelen ligger i user secrets, aldri i kildekoden eller repoet. I produksjon må connection string, databasebruker og passord lagres som sikre secrets.

### Testdekning
Sikkerhetsreglene er dekket av automatiske Unit-tester. Se [Testing scenarioer og resultater](#testing-scenarioer-og-resultater) for hele oversikten.

| Sikkerhetstiltak | Verifisert av test |
|---|---|
| Admin-funksjoner krever administratorrolle | Admin-controller uten administratorrolle |
| CSRF-beskyttelse | POST-metoder i admin-, account- og alle controllere har anti-forfalskningsbeskyttelse |
| Open redirect | Ekstern eller manipulert URL sender brukeren til hjemmesiden (4/4 tilfeller), lokal URL brukes |
| Kartlegging av brukere | Ukjent bruker og feil passord gir samme feilmelding |
| Brute force | Mislykket innlogging aktiverer lockout, låst bruker får generell feilmelding |
| Innlogging kreves | Logout krever innlogging |
| Ressursbasert tilgang | Autorisert visning gir ressursen, uautorisert gir `ForbidResult`, listen viser bare lesbare ressurser |

## Databaseløsning
Applikasjonen bruker MariaDB som relasjonsdatabase. Entity Framework Core fungerer som ORM og kobler applikasjonen til databasen gjennom `HeimevernetDbContext`. Datatilgang er samlet i repository-klasser, blant annet for ressurser, ressursbehov, ressurstyper og ressursrapporter.

Databasen inneholder både applikasjonsdata og brukerinformasjon fra ASP.NET Core Identity. 

Ressurser og ressursbehov bruker soft delete. Det betyr at slettede poster skjules fra vanlige spørringer, men beholdes i databasen for historikk. Et ressursbehov kan ha flere behovslinjer, forespørsler og logger. Relasjonene håndteres med fremmednøkler og Entity Framework Core.

Databasestrukturen versjonshåndteres med Entity Framework Core-migreringer. Ved oppstart kjører applikasjonen `Database.Migrate()`, slik at nye migreringer blir brukt automatisk. I lokal utvikling startes MariaDB av Aspire i en Docker-container, og data beholdes gjennom et Docker-volume når containeren startes på nytt.

Databaseforbindelsen leveres gjennom connection string-en `heimevernetdb`. I produksjon må connection string, databasebruker og passord lagres som sikre secrets, og databasen må ha regelmessig backup og testet gjenoppretting.

## Testing scenarioer og resultater

### Brukervennlighetstester
Brukervennlighets tester ble utført til en begrenset grad grunnet tidspress. Det er planlagt å utføre flere bruker-tester videre.

Det ble hovedsakelig påpekt to UX-problemer:
* Vanskelig å se enkelte knapper
* Mobil-grensesnitt har problemer med forsvinnende elementer

Disse har blitt notert og vil jobber med for å fikse videre i utviklingen.

### UnitTests
Testkjøringen inneholdt **38 testkjøringer**. Alle testene bestod: **38 bestått, 0 feilet og 0 hoppet over**.

| Område | Scenario | Forventet resultat | Resultat |
|---|---|---|---|
| Innlogging | GET login med return URL | Login-viewmodell inneholder lokal return URL | Bestått |
| Innlogging | POST login med ugyldig modell | Samme viewmodell returneres | Bestått |
| Innlogging | Gyldig innlogging med lokal URL | Brukeren videresendes til lokal URL | Bestått |
| Innlogging | Ugyldig e-post eller passord | Innloggingsside vises med generell feilmelding | Bestått |
| Passord | Passordtilbakestilling uten kode eller e-post | `BadRequest` returneres | Bestått |
| Innlogging | Access denied-side | Standard view returneres | Bestått |
| Innlogging | Logout | Brukeren logges ut og sendes til innlogging | Bestått |
| Hjem | GET startsiden | Standard view returneres | Bestått |
| Kart | GET kartvisning | Standard view returneres | Bestått |
| Kart | Permanente markører uten data | Tom `Ok`-respons returneres | Bestått |
| Kart | Offentlige kriser uten oppdateringer | Tom JSON-liste returneres | Bestått |
| Feilhåndtering | Feil uten aktiv aktivitet | `TraceIdentifier` brukes som `RequestId` | Bestått |
| Ressurser | Manglende ressurs-ID | HTTP 404 returneres uten repository-oppslag | Bestått |
| Ressurser | Autorisert visning av ressurs | Ressurs mappes til korrekt viewmodell | Bestått |
| Ressurser | Uautorisert visning av ressurs | `ForbidResult` returneres | Bestått |
| Ressurser | Ressurs-ID finnes ikke | HTTP 404 returneres | Bestått |
| Ressurser | Autorisert bildevisning | Bildedata returneres som fil med riktig innholdstype | Bestått |
| Ressurser | Liste over ressurser | Bare lesbare ressurser vises | Bestått |
| Personvern | GET personvernside | Standard view returneres | Bestått |
| Sikkerhet | Admin-controller uten administratorrolle | Administratorrolle kreves | Bestått |
| Sikkerhet | POST-metoder i admin-controller | Alle har anti-forfalskningsbeskyttelse | Bestått |
| Sikkerhet | POST-metoder i account-controller | Alle har anti-forfalskningsbeskyttelse | Bestått |
| Sikkerhet | POST-metoder i alle controllere | Alle POST-metoder har anti-forfalskningsbeskyttelse | Bestått |
| Sikkerhet | Logout | Innlogging kreves | Bestått |
| Sikkerhet | Innlogging med ekstern eller manipulert URL | Brukeren sendes til hjemmesiden, ikke ekstern URL | Bestått, 4/4 tilfeller |
| Sikkerhet | Innlogging med lokal URL | Lokal URL brukes etter innlogging | Bestått |
| Sikkerhet | Ukjent bruker og feil passord | Samme generelle feilmelding brukes | Bestått |
| Sikkerhet | Innlogging for låst bruker | Generell feilmelding vises | Bestått |
| Sikkerhet | Mislykket innlogging | Lockout aktiveres ved mislykket forsøk | Bestått |
| Geografisk avstand | To identiske koordinater | Avstanden er 0 km | Bestått |
| Geografisk avstand | Avstand A til B og B til A | Avstanden er symmetrisk | Bestått |
| Geografisk avstand | Avstand Oslo–Bergen | Avstanden er mellom 305 og 306 km | Bestått |
| Geografisk avstand | Antipodale punkter | Avstanden er omtrent halve jordens omkrets | Bestått |
| Geografisk avstand | Én lengdegrad ved ekvator | Avstanden er omtrent 111–112 km | Bestått |
| System | Oppstart av applikasjonen | Applikasjonen starter og hjemmesiden svarer vellykket | Bestått |

Den parameteriserte sikkerhetstesten kjøres med fire ulike URL-varianter. Derfor blir det **38 testkjøringer**, selv om oversikten inneholder **35 testmetoder**.


## Vår bruk av KI i prosjektet
KI verktøyene gruppen har brukt har vært blant annet GitHub Copilot Chat, ChatGPT, Claude og Anara.

Disse har blitt brukt på følgende måter:

* Hjelp med å debugge og finne løsninger på problemer som har oppstått underveis.
* Lage unit-tester før de ble sjekket av gruppe medlem.
* Lage en Markdown oversikt av UnitTests, samt formatering for å sette opp prosjektet på ny maskin.
* For å få rask hjelp med småting, slik som at kartstørrelsen tilpasser seg skjermer automatisk.
* Tutorials fra IS-202 ble brukt som treningsdata for å gi bedre forståelse av hvordan koden fungerer.
* Bruk av KI for å navigere mellom forskjellige mapper og instillinger i Visual Studio.
* Løse større problemer, slikt som rolle-basert tilgang
* Forbedre dokumentasjon i koden 
* Sette opp JavaScript-koden og til å forklare hvordan HTML fungerer og hjelpet med å sette det opp men vi har gått igjennom det selv.
