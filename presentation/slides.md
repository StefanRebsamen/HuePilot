---
theme: default
aspectRatio: 4/3

# some information about your slides (markdown enabled)
title: HuePilot — Sichere KI-Integration für Philips Hue
info: |
  ## Slidev Starter Template
  Presentation slides for developers.

  Learn more at [Sli.dev](https://sli.dev)
# apply UnoCSS classes to the current slide
class: text-center
# slide transition: https://sli.dev/guide/animations.html#slide-transitions
transition: slide-left
# enable Comark Syntax: https://comark.dev/syntax/markdown
comark: true
# duration of the presentation
duration: 35min
layout: cover 
---

# HuePilot

## Ein Beispiel für sichere Integration von KI in eine Anwendung

Stefan Rebsamen, Noser Engineering Bern

---

# Agenda

- Einführung Philips Hue und HuePilot
- Erster Ansatz: Strukturierte Ausgaben: Katalog rein, Absicht raus
- Zweiter Ansatz: Tool-Calling: entdecken, dann vorschlagen
- Allgemeine Integration mittels MCP

---
layout: section
---

# Philips Hue und HuePilot

---
---

# Übersicht Philips Hue

<div class="text-image">
<div>

Smart-Home System auf Basis von ZigBee Mesh

Bridge Fungiert als Zentrale eines Hue Setups

- kommuniziert mittels ZigBee Mesh drahtlos mit den Lichtern
- stellt Cloud-Integration bereit
- läss sich mit diversen Apps verbinden
- bietet ein REST API als Interface

</div>
    <img src="./images/Hue.png"/>
</div>


---
---

# HuePilot Bridge Simulator

<div class="text-image">
<div>

Für Demonstrationszwecke

- Simuliert eine Bridge
- Anzeige und Steuerung von Lichtern über eine Website
- Bietet dasselbe REST API (zumindest was wir benötigen)

</div>

<img src="./images/Simulator.png" />

</div>


---
---

# Hue Pilot

<div class="text-image">
<div>

- Blazor-Applikation, um zuhause via Text-Eingaben die Lichter anzusteuern
- privates 'Bastelprojekt' und Spielwiese
- *nicht für produktiven Einsatz gedacht*
- grössenteils duch KI generiert
- verwendet OpenAI gpt-4.1-mini als LLM

</div>

<img src="./images/HuePilot.png" />

</div>

---

# Grundsatz für KI Integration

<div class="callout">

Das Modell schlägt eine Absicht vor. Vertrauenswürdiger Anwendungs-Code autorisiert die Ausführung.

</div>

```mermaid
flowchart TD
    Anfrage[Benutzeranfrage] --> Parser[KI-Parser]
    Parser --> Intent[nicht vertrauenswürdiges HueIntent]
    Intent --> Resolve[Ressourcen entdecken + auflösen]
    Resolve --> Validate[HueActionValidator<br/>Typ / Wert / Operation]
    Validate --> Action[ausführbare HueAction]
    Action --> Service[IHueService]
    Service --> Bridge[Bridge]
```

<!-- Notes (1:00): Das ist die einzige Architekturdiagramm, die wir brauchen. Betonen Sie, dass sowohl KI-Ansätze als auch der MCP-Server an derselben vertrauenswürdigen Grenze zusammenlaufen. -->

---

# Was hier „sicher“ bedeutet

| Modell-Ausgabe kann…                                                            | HuePilot muss…                                                             |
|---------------------------------------------------------------------------------|----------------------------------------------------------------------------|
| syntaktisch gültig, aber semantisch falsch sein                                 | das Ziel anhand der aktuellen Ermittlung auflösen                          |
| einen erfundenen Namen oder eine ID enthalten                                   | ablehnen; nicht raten oder ersetzen                                        |
| mehrdeutig sein                                                                 | eine Rückfrage stellen                                                     |
| eine nicht unterstützte Operation oder einen nicht unterstützten Wert enthalten | eine Operation, einen Typ, einen Bereich und eine Farb-Whitelist erzwingen |
| eine Mehrfachaktion enthalten                                                   | jede vorgeschlagene Aktion unabhängig validieren                           |

**Ein JSON-Schema ist ein Vertrag über die Form – keine Autorisierung zur Steuerung von Geräten.**

---

# Eine Domänengrenze, drei Aufrufer

```mermaid
flowchart TD
    UI[Blazor-Chat-UI] --> Parser[Strukturierter Parser / Tool-Parser]
    Client[MCP-Client] --> Tools[HueMcpTools]
    Parser --> Boundary[Ressourcen-Ermittlung + HueActionValidator]
    Tools --> Boundary
    Boundary --> Service[IHueService]
    Service --> Bridge[Hue Bridge]
```

- `IIntentParser` hält die UI unabhängig von der gewählten KI-Methode.
- `IHueService` hält den Bridge-Zugriff hinter einer anwendungs-eigenen Vereinbarung.
- Die Sicherheitslage ist gemeinsam; **die Modell-/Provider-Oberfläche ist austauschbar**.

---
layout: section
---

# Ansatz 1

## Strukturierte Ausgaben: Katalog rein, Absicht raus

---

# Vertrag für strukturierte Ausgaben

Der Parser sendet:

1. Eine System-Message, die unterstützte Operationen und das Rückfrageverhalten definiert.
2. Kürzlichen Chat-Kontext (bis zu 12 Runden).
3. Einen serialisierten Katalog der aktuell ermittelten Ressourcen und Gruppenbeziehungen.
4. Die jüngste Benutzeranfrage.

Das gewünschte Modell-Kontingent ist ein JSON-Objekt mit einem Array `intents`.

```json
{
  "intents": [{
    "operation": "SetBrightness",
    "targetName": "Desk Lamp",
    "targetType": "light",
    "brightnessPercent": 40,
    "color": null,
    "clarificationQuestion": null
  }]
}
```

---

# Was strukturierte Ausgaben uns bringen

```mermaid
flowchart TD
    Catalog[entdeckter Katalog + Anfrage] --> Model[eine Modellbeantwortung]
    Model -->|JSON-Modus| Intent[deserialisiere HueIntents]
    Intent --> Validate[in der Anwendung auflösen + validieren]
```

- **Ein Roundtrip** im normalen Pfad.
- Ein stabiler, prüfbarer DTO-Vertrag (`HueIntent`).
- Einfache Telemetrie: eine Anfrage, eine Modellantwort.
- Funktioniert gut, wenn der Ressourcen-Katalog klein genug ist, um im Kontext mitgeliefert zu werden.

---

# Was es uns *nicht* bringt

```text
Gültiges JSON ≠ gültige Aktion

{ "targetName": "Kitchen", "operation": "ActivateScene" }
```

Mögliche Probleme trotz gültigen JSON:

- `Kitchen` kann ein Raum sein, kein vorhandenes Szenario.
- Zwei Ressourcen können denselben Anzeigenamen teilen.
- Der Katalog kann sich seit dem Aufbau der Prompt geändert haben.
- Eine Farbe oder Helligkeit kann außerhalb des unterstützten Sets/Bereichs liegen.

<div class="callout">HuePilot löst Namen auf und validiert die daraus resultierende Absicht erneut; es führt deserialisiertes JSON nie direkt aus.</div>

---

# Fehlerpolitik bei strukturierten Ausgaben

| Bedingung                                        | Erwartetes Verhalten                                             |
|--------------------------------------------------|------------------------------------------------------------------|
| Modell kann ein Ziel nicht identifizieren        | Rückfrage stellen                                                |
| Anfrage verwendet eine nicht unterstützte Aktion | klären; niemals improvisieren                                    |
| doppelte Ressourcennamen                         | passende Treffer benennen und nach Raum/Gruppe fragen            |
| ungültige Helligkeit oder Farbe                  | mit einer nutzerlesbaren Einschränkung ablehnen                  |
| kein konfigurierter Provider-Key                 | serverseitig fehlschlagen; kein Key wird an den Browser gesendet |

**Designentscheidung:** Unsicherheit für den Nutzer sichtbar machen, statt eine „best effort“-Änderung in ihrem Zuhause
vorzunehmen.

---

## Wann strukturierte Ausgaben passend sind

- Das Aktionsvokabular ist klein und stabil.
- Sie können einen kompakten Ressourcen-Katalog pro Anfrage senden.
- Eine einzelne Anfrage-zu-Absicht-Transformation reicht aus.
- Sie wollen einen schnellen, einfachen Pfad mit geringer Komplexität.

<div class="callout">

Wählen Sie diesen Ansatz, wenn die **Anwendung bereits den Kontext hat**, den das Modell für einen begrenzten Vorschlag
braucht.

</div>

---
layout: section
---

# Ansatz 2

## Tool-Calling: entdecken, dann vorschlagen

---

## Das Modell erhält nur zwei Anwendungstools

| Tool                 | Zweck                                                              | Seiteneffekt |
|----------------------|--------------------------------------------------------------------|--------------|
| `lookup_resources`   | sucht im serverseitigen aktuellen Katalog nach Namen/Typ/Gruppe    | keiner       |
| `propose_hue_action` | schlägt eine Steuerung, einen Status oder eine Ressourcenliste vor | **keiner**   |

Die Tool-Schemas begrenzen:

- Operation-Enum und akzeptierte Zieltypen
- erforderliche Felder und `additionalProperties: false`
- Typ der Helligkeit und Form des Farbfelds

Die Anwendung – nicht das Schema – prüft vorgeschlagene Ressourcendetails gegen den gelieferten Katalog.

---

## Eine begrenzte Agentenschleife

```mermaid
flowchart TD
    Request[Anfrage] --> Model[Modell]
    Model -->|lookup_resources| Lookup[Server durchsucht aktuellen Katalog]
    Lookup -->|genaue IDs + Gruppen| Model
    Model -->|propose_hue_action| Proposal[parse + validiere Vorschlag]
    Model -->|Klartextfrage| Question[frage zurück]
```

maximale Modellrunden: 8

- Parallele Tool-Aufrufe sind für zusammengesetzte Anfragen zulässig.
- Die Schleife kann keine beliebigen Funktionen aufrufen und auch nicht unendlich laufen.

---

## Verankerung mit opaken IDs: das beabsichtigte Protokoll

```mermaid
sequenceDiagram
    participant Model as Modell
    participant Server
    Model->>Server: lookup_resources("Desk", "light", "Office")
    Server-->>Model: ID, Name, Typ, Gruppen
    Model->>Server: propose_hue_action(targetId, TurnOn)
```

- Die Prompt-Anweisung sagt dem Modell, nur IDs zu verwenden, die **in der aktuellen Anfrage** zurückgegeben wurden.
- Die Anwendung löst ein ID-/Namenspaar gegen den bereitgestellten Ressourcen-Katalog auf und verwirft Mehrdeutigkeit.
- Gruppenfilter disambiguieren doppelte Namen.
- Der aktuelle Parser hat außerdem einen Fallback mit eindeutigen Namen; eine reine IDs-Policy müsste diesen Fallback
  entfernen.

---

## Zusammengesetzte Anfragen bleiben explizit

> „Schalte Desk und Pinboard ein.“

Die Prompt-Anweisung richtet das Modell an zu:

1. Jede benannte Ressource zu suchen.
2. `propose_hue_action` einmal pro Ziel aufzurufen – ggf. in einer parallelen Tool-Call-Antwort.
3. Die Planung zu beenden; kein Ziel stillschweigend auszulassen.

HuePilot kombiniert gültige Vorschläge und validiert danach jede daraus resultierende Aktion, bevor eine Ausführung
erfolgt.

<div class="callout">Mehrere Aktionen sind kein Grund, die Validierung pro Aktion zu schwächen.</div>

---

## Tool-Calling endet trotzdem an derselben Schranke

```mermaid
flowchart TD
    Arguments[Tool-Argumente] --> Parse[ParseProposal]
    Parse -->|löst ID/Namen innerhalb des Katalogs auf<br/>prüft Gruppenbeziehung| Intent[HueIntent]
    Intent --> Validator[HueActionValidator]
    Validator --> UI[Vorschlag im UI angezeigt]
    UI --> Execute[separater Ausführungsaufruf]
```

Der Parser akzeptiert einen **Vorschlag**, keine Nebenwirkung. Die aktuelle UI rendert diesen Vorschlag, bevor sie die
Ausführung aufruft, bietet aber noch keinen expliziten Bestätigungs-Gate an.

---

## Wann Tool-Calling die richtige Wahl ist

- Der Katalog ist groß, dynamisch oder zu teuer, um ihn in jeden Prompt zu packen.
- Anfragen benötigen mehrstufige Ressourcen-Ermittlung und Gruppen-Disambiguierung.
- Sie schätzen eine nachvollziehbare Spur aus Lookup- und Proposal-Aufrufen.
- Zusätzliche Modellrunden und Latenz sind akzeptabel.

<div class="callout">

Wählen Sie diesen Ansatz, wenn das Modell **kontextuelle Informationen von der Anwendung anfragen muss**, aber nie
Autorität zur Ausführung benötigt.

</div>

---

## Die beiden Ansätze sind keine Konkurrenten in der Sicherheit

| Dimension              | Strukturierte Ausgaben        | Tool-Calling                                      |
|------------------------|-------------------------------|---------------------------------------------------|
| Modell-Interaktion     | eine Abschlussantwort         | begrenzte Mehrschritt-Schleife                    |
| Ressourcen-Grounding   | kompletter Katalog im Prompt  | gezieltes Laufzeit-Lookup                         |
| normale Latenz/Kosten  | niedriger                     | höher / variabel                                  |
| Trace                  | Anfrage + JSON-Antwort        | Tool-Call-Transkript + Ergebnisse                 |
| am besten geeignet für | kompakten, begrenzten Kontext | dynamische Ermittlung und zusammengesetzte Arbeit |
| finale Autorität       | Anwendungs-Validator          | Anwendungs-Validator                              |

---

## Selektionsheuristik

```mermaid
flowchart TD
    Start{Kann die Anwendung alle relevanten<br/>Informationen billig bereitstellen?}
    Start -->|ja| Structured[strukturierte Ausgaben sind<br/>der einfachere Standard]
    Start -->|nein| Tools[Tool-Calling ruft nur ab,<br/>was nötig ist]
    Structured --> Safe[aktuelle Ressourcen auflösen + validieren<br/>+ vor dem Mutieren bestätigen]
    Tools --> Safe
```

Halten Sie den provider-spezifischen Parser hinter `IIntentParser`; das Ändern der Integration sollte die
Sicherheitsgrenze nicht verschieben.

# MCP-Server: separates Host, kein Umgehungspfad

```mermaid
flowchart LR
    Client[MCP-Client] -->|HTTP /mcp<br/>zustandslos| Tools[HueMcpTools]
    Tools --> Discover[frische Ressourcen-Ermittlung]
    Discover --> Validate[HueActionValidator + IHueService]
    Validate --> Bridge[Hue Bridge]
```

- Der Server registriert Tools aus seiner Assembly und stellt einen zustandslosen HTTP-Endpunkt unter `/mcp` bereit.
- Bridge-Adresse und Anwendungsschlüssel kommen aus **User Secrets**, niemals aus MCP-Argumenten.
- MCP hat seinen eigenen Host/Prozess, nutzt aber dieselben Domänendienste und Validierungsregeln.
- **Deployment-Hinweis:** Dieser Host konfiguriert keine Authentifizierung oder Autorisierung; betreiben Sie ihn nur
  hinter einer geeigneten vertrauenswürdigen Netzwerk-/Authentifizierungsgrenze.

---

## MCP-Tool-Oberfläche: eng und explizit

| Lesen                | Mutierend            |
|----------------------|----------------------|
| `list_hue_resources` | `set_hue_power`      |
| `get_hue_status`     | `set_hue_brightness` |
|                      | `set_hue_color`      |
|                      | `activate_hue_scene` |

Muster für Mutationen:

1. Client listet/ermittelt eine aktuelle Ressourcen-ID.
2. Server aktualisiert die Ressourcen vor der Mutation erneut.
3. Server prüft ID-Eindeutigkeit, erlaubten Typ, Szenen-/Gruppenbeziehung und Werte.
4. Der gemeinsame Validator erstellt die Aktion; erst dann ruft `IHueService` Hue auf.

---

## MCP-Operationen und Beobachtbarkeit

- `McpLoggingMiddleware` zeichnet MCP-Anfrage-/Antwort-Payloads mit einer begrenzten Capturesize auf (standardmäßig 16
  KiB).
- Abbruchsignale propagieren an Bridge-Lookup- und Steuerungsaufrufe.
- Bridge-Konnektivitätsfehler geben eine sichere, verständliche Meldung zurück – keine Stacktraces oder Credentials.
- Der Server bietet keine beliebigen URLs, keine Dateisystemzugriffe und kein uneingeschränktes Proxy-Tool an.

<div class="callout">MCP erweitert, wer eine Funktion anfragen kann; es darf nicht erweitern, was diese Funktion tun darf.</div>

---
layout: section
---

# Takeaways

1. **Verankern** Sie KI-Ausgaben in Ressourcen, die Ihre Anwendung selbst ermittelt hat.
2. **Validieren** Sie semantische Absichten serverseitig – Schemas und Tool-Definitionen reichen nicht aus.
3. **Trennen** Sie Vorschlag und Ausführung für jeden Seiteneffekt-Pfad.
4. **Wiederverwenden** Sie eine gemeinsame Domänen-Sicherheitsgrenze für strukturierte Ausgaben, Tool-Calling und MCP.

## Fragen?
