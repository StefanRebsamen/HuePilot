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

- Hue, Simulator und HuePilot
- Gemeinsame Aufgabe und Sicherheitsgrenze
- KI-Integration
    - Strukturierte Ausgabe
    - Tool-Calling
- MCP-Server
- Vergleich, Demo und Fragen · 8 Min.

---
layout: section
---

# Hue, Simulator und HuePilot

---
---

# Übersicht Philips Hue

<div class="text-image">
<div>

Smart-Home System auf Basis von ZigBee Mesh

Bridge fungiert als Zentrale eines Hue Setups

- kommuniziert drahtlos mit den Lichtern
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

*für Demonstrationszwecke*

- simuliert eine Bridge
- Anzeige und Steuerung von Lichtern über eine Website
- bietet dasselbe REST API <br>(zumindest was wir benötigen)

</div>

<img src="./images/Simulator.png" />

</div>


---
---

# Hue Pilot

<div class="text-image">
<div>

- Blazor-Applikation, um zu Hause via Text-Eingaben die Lichter anzusteuern
- privates 'Bastelprojekt' und Spielwiese, *nicht für produktiven Einsatz gedacht*
- verwendet die OpenAI Responses API; das Modell ist konfigurierbar

</div>

<img src="./images/HuePilot.png" />

</div>

---
layout: section
---

# KI-Integration

## Strukturierte Ausgabe

## Tool Calling

---

# Grundsatz

<div class="callout">

Das Modell schlägt eine Absicht vor. **Vertrauenswürdiger Anwendungs-Code** autorisiert die Ausführung.

</div>

1. Benutzeranfrage
2. KI-Parser → nicht vertrauenswürdiges HueIntent
3. Resolver: Ressourcen entdecken + auflösen
4. Validierung → ausführbare HueAction
5. IHueService
6. Bridge (bzw. Simulator)

<!-- 2 Min.: Die Anwendung ermittelt den Katalog vor der Modellanfrage. Das Modell liefert einen Vorschlag; Resolver und Validator prüfen ihn. Die UI zeigt den Plan und führt ihn ohne zusätzliche Bestätigung aus. -->


---

# Strukturierte Ausgabe: Ablauf

Der Parser sendet:

1. Einen System-Prompt, welcher unterstützte Operationen und das Rückfrageverhalten definiert.
2. Kürzlichen Chat-Kontext (bis zu 12 Nachrichten).
3. Einen serialisierten Katalog der aktuell ermittelten Ressourcen und Gruppenbeziehungen.
4. Die jüngste Benutzeranfrage.

Die erwartete Modellantwort ist ein JSON-Objekt:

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

# Strukturierte Ausgabe: Chat-Nachrichten

```text
system     Rolle, erlaubte Operationen, Ausgabeformat, Rückfragen
user       Vorherige Anfrage                         ┐
assistant  Vorherige Antwort                         ├ bis zu 12
...                                                  ┘ Nachrichten
user       Available Hue resources: [Katalog als JSON]
           Latest request: Schalte die Schreibtischlampe ein
```

- Der Chat-Verlauf liegt im aktuellen Server-Circuit; nur die jüngsten Nachrichten werden mitgesendet.
- Der Katalog wird pro Anfrage durch `IHueService` ermittelt und als Daten übergeben.

---

# Strukturierte Ausgabe: API-Aufruf

```csharp
var messages = CreateConversationMessages(SystemPrompt, history);
messages.Add(ResponseItem.CreateUserMessageItem(
    $"Available Hue resources: {catalog}\nLatest request: {request}"));

var options = new CreateResponseOptions(model, messages) {
    StoredOutputEnabled = false,
    TextOptions = new ResponseTextOptions {
        TextFormat = ResponseTextFormat.CreateJsonObjectFormat()
    }
};
var response = await client.CreateResponseAsync(options, ct);
```

JSON-Modus verlangt ein JSON-Objekt; das `intents`-Format wird per Prompt beschrieben und anschliessend in der Anwendung
geprüft. Er erzwingt hier kein JSON-Schema.

<!-- 2 Min.: Vereinfachter Auszug aus dem Parser. Anschliessend ParseIntents und HueIntentResolver erklären. -->


---

# Strukturierte Ausgabe: Was es uns *nicht* bringt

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

# Tool-Calling

Das Modell erhält nur zwei Anwendungstools

| Tool                 | Zweck                                                              | Seiteneffekt |
|----------------------|--------------------------------------------------------------------|--------------|
| `lookup_resources`   | sucht im serverseitigen aktuellen Katalog nach Namen/Typ/Gruppe    | keiner       |
| `propose_hue_action` | schlägt eine Steuerung, einen Status oder eine Ressourcenliste vor | **keiner**   |

Die Tool-Schemas begrenzen:

- Operation-Enum und akzeptierte Zieltypen
- erforderliche Felder und `additionalProperties: false`
- Typ der Helligkeit und Form des Farbfelds

Die Anwendung – nicht das Schema – prüft vorgeschlagene Ressourcendetails gegen den gelieferten Katalog.

<!-- 2 Min.: Tool-Schemas beschreiben Argumente; der Anwendungscode implementiert die Funktionen. Beide Tools sind hier nebenwirkungsfrei. -->

---

# Tool-Calling: Modell und Anwendung im Dialog

```text
system    Nutze die Tools; suche benannte Ziele vor einem Vorschlag.
user      Schalte Desk ein.
assistant tool_call: lookup_resources(query="Desk", ...)
tool      { resources: [{ id: "…", name: "Desk", ... }] }
assistant tool_call: propose_hue_action(operation="TurnOn", targetId="…", ...)
tool      Proposal accepted for application validation.
assistant Ende / Text
```

Die Anwendung führt jeden Tool-Aufruf lokal aus und ergänzt die Antwort mit der zugehörigen Tool-Call-ID. Erst danach
folgt bei Bedarf der nächste Modellaufruf.

<!-- 2 Min.: Schema und Trace sind gekürzt. Das Modell ruft keine lokale Funktion direkt auf: Es fordert sie an, und die Anwendung entscheidet, wie sie reagiert. -->

---

# Tool-Calling: Tools registrieren und Schleife steuern

```csharp
for (var turn = 0; turn < 8; turn++) {
    var options = new CreateResponseOptions(model, messages) {
        ParallelToolCallsEnabled = true, StoredOutputEnabled = false
    };
    options.Tools.Add(LookupResourcesTool);
    options.Tools.Add(ProposeActionTool);
    options.IncludedProperties.Add(
        IncludedResponseProperty.ReasoningEncryptedContent);
    var response = (await client.CreateResponseAsync(options, ct)).Value;
    // Output-Items übernehmen; Tool-Calls lokal verarbeiten und
    // zugehörige FunctionCallOutput-Items hinzufügen
}
```

Die Speicherung der Responses-Objekte beim Provider ist deaktiviert. Output-Items und verschlüsselter Reasoning-Kontext bleiben für die Tool-Schleife im Speicher. Der System-Prompt verlangt Lookups; die Anwendung prüft Vorschläge gegen den Katalog.

<!-- 2 Min.: Vereinfachter Code; maximal 25 Ressourcen und 25 Gruppen pro Lookup. Bei ungültigem Vorschlag endet die Planung mit einer Rückfrage. -->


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
    Structured --> Safe[Katalogreferenzen auflösen + validieren<br/>+ Plan anzeigen und ausführen]
    Tools --> Safe
```

Halten Sie den provider-spezifischen Parser hinter `IIntentParser`; das Ändern der Integration sollte die
Sicherheitsgrenze nicht verschieben.

---
layout: section
---

# MCP Server

---

# MCP: ein ergänzender Zugang

```mermaid
flowchart LR
    Client[MCP-Client] -->|HTTP /mcp<br/>zustandslos| Tools[HueMcpTools]
    Tools --> Discover[frische Ressourcen-Ermittlung]
    Discover --> Validate[HueActionValidator + IHueService]
    Validate --> Bridge[Hue Bridge]
```

- MCP standardisiert den Zugriff externer Clients auf Tools; es ist keine dritte Planungsstrategie.
- Der separate Server bietet Lese- und Mutationstools und prüft Ressourcen vor jeder Mutation erneut.
- Im Unterschied zum Chat-Planungstool können MCP-Mutationstools Geräte direkt steuern.

<!-- 1 Min.: OpenCode kann für Mutationen eine Genehmigung verlangen; der MCP-Server selbst ist keine Benutzer-Autorisierungsgrenze. -->

---

# MCP: konkrete Tools und Kontrollfluss

| Lesen                | Geräte steuern                        |
|----------------------|---------------------------------------|
| `list_hue_resources` | `set_hue_power`                       |
| `get_hue_status`     | `set_hue_brightness`, `set_hue_color` |
|                      | `activate_hue_scene`                  |

1. Der Client ermittelt Ressourcen und verwendet eine zurückgegebene ID.
2. Der Server lädt den Katalog erneut und prüft Ziel, Operation und Werte.
3. Eine gültige Aktion wird über `IHueService` ausgeführt.

<!-- 1 Min.: Der MCP-Client steuert seine Modellinteraktion selbst. Der Server verwendet den gemeinsamen Validator, aber keine Chat-Planungsschleife. -->

---

# Demo und Vergleich

1. Im Simulator zwei gleichnamige Szenen in unterschiedlichen Räumen zeigen.
2. Dieselbe klare Anfrage mit beiden Ansätzen stellen; technische Details vergleichen.
3. Eine mehrdeutige Szene anfragen: Wird nach dem Raum gefragt?
4. Modellaufrufe, Tool-Aufrufe und Zeit beobachten; keine Einzelmessung verallgemeinern.

<!-- 6 Min. inklusive Umschalten und Diskussion. Fallback ohne Live-API: Anhand der beiden Flussdiagramme den erwarteten Ablauf und die Rückfrage erklären. -->

---

# Wie würde man die Ansätze evaluieren?

- Gleiche Anfragen und gleicher gefälschter Hue-Katalog für beide Ansätze.
- Klare, mehrdeutige, ungültige und zusammengesetzte Anfragen sowie Follow-ups testen.
- Korrektheit und sichere Rückfragen zuerst messen, danach Aufrufe, Latenz und Kosten.
- Modellantworten variieren: Fälle wiederholen; Pläne prüfen, ohne Geräte zu steuern.

<!-- 2 Min.: Die Offline-Tests prüfen deterministische Regeln. Für einen Live-Modellvergleich gibt es derzeit keinen fertigen Evaluationsrunner. -->

---

# Takeaways

1. **Verankern** Sie KI-Ausgaben in Ressourcen, die Ihre Anwendung selbst ermittelt hat.
2. **Validieren** Sie semantische Absichten serverseitig – Schemas und Tool-Definitionen reichen nicht aus.
3. **Trennen** Sie Vorschlag und Ausführung für jeden Seiteneffekt-Pfad.
4. **Wiederverwenden** Sie eine gemeinsame Domänen-Sicherheitsgrenze für strukturierte Ausgaben, Tool-Calling und MCP.

## Fragen?
