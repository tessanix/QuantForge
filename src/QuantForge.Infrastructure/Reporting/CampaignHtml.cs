using System.Globalization;
using System.Net;
using System.Text.Json;

namespace QuantForge.Infrastructure.Reporting;

/// <summary>Vue locale bornée. Les totaux portent toujours sur la campagne entière.</summary>
internal static class CampaignHtml
{
    public static string Render(CampaignSummary summary, IReadOnlyList<CampaignRow> preview)
    {
        var name = WebUtility.HtmlEncode(summary.Name);
        static string Count(long value) => value.ToString("N0", CultureInfo.GetCultureInfo("fr-FR"));
        var scope = summary.Rows > preview.Count
            ? $"Aperçu limité aux {Count(preview.Count)} premières lignes sur {Count(summary.Rows)}. Les filtres et le tri portent sur cet extrait."
            : "Les filtres et le tri portent sur toutes les lignes.";

        // Le sérialiseur par défaut échappe les délimiteurs HTML, y compris dans les diagnostics.
        return $$$"""
            <!doctype html>
            <html lang="fr">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
            <title>{{{name}}} · QuantForge</title>
            <style>
            *{box-sizing:border-box}
            body{margin:0;background:#f4f6f7;color:#172d39;font:14px/1.5 system-ui,sans-serif;font-variant-numeric:tabular-nums}
            main{margin:auto;max-width:1450px;padding:clamp(16px,3vw,48px)}
            header{border-top:4px solid #08786d;padding-top:16px}
            header strong{color:#08665d;letter-spacing:.13em;text-transform:uppercase;font-size:12px}
            h1{margin:12px 0 0;font-size:clamp(26px,3vw,38px);letter-spacing:-.03em;overflow-wrap:anywhere}
            h2{margin:28px 0 0;font-size:21px}
            p{margin:4px 0 16px;color:#465e6a}
            dl{margin:0;display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));border-radius:8px;overflow:hidden}
            dl div{background:#193644;color:white;padding:16px 20px}
            dt{color:#d6e5ec}
            dd{margin:2px 0 0;font-size:26px;font-weight:650}
            .filters{display:flex;flex-wrap:wrap;gap:12px;align-items:end;margin:16px 0}
            label{font-size:13px;font-weight:600;flex:1;min-width:min(100%,165px)}
            label:first-child{flex:2}
            input,select,button{background:white;color:inherit;font:inherit;border:1px solid #b8c7cd;border-radius:5px;padding:8px 11px}
            input,select{width:100%;margin-top:4px;font-weight:400;height:39px}
            button{cursor:pointer;min-height:39px}
            button:hover{background:#e2eeed}
            :focus-visible{outline:3px solid #1974b6;outline-offset:-3px}
            .grid{overflow:auto;background:white;border:1px solid #d5dfe3;border-radius:8px;max-height:70vh}
            table{border-collapse:separate;border-spacing:0;width:100%;font-size:13px;text-align:left}
            th,td{border-bottom:1px solid #e1e8eb;white-space:nowrap;padding:10px}
            th{background:#e8eff2;position:sticky;top:0;padding:0;z-index:1}
            th button,td button{border:none;background:none;border-radius:0;text-align:inherit;width:100%}
            th button:after{content:" ↕";color:#48636e}
            th[aria-sort=ascending] button:after{content:" ↑"}
            th[aria-sort=descending] button:after{content:" ↓"}
            td button{color:#076961;font-weight:650;padding:4px;white-space:normal;overflow-wrap:anywhere;min-width:145px;max-width:255px}
            td:first-child{padding:1px 6px}
            tr:hover td{background:#f1f8f7}
            .amount{text-align:right}
            .loss,.Failed{color:#a22636}
            .gain,.Complete{color:#076459}
            .Incomplete{color:#895008}
            .detail{white-space:pre-wrap;overflow-wrap:anywhere;color:#334d59;background:#f5f8fa;padding:16px}
            .detail div{max-width:min(90vw,1024px)}
            small{display:block;color:#546975;font-size:12px;white-space:normal;overflow-wrap:anywhere;max-width:205px}
            td:first-child small{padding:0 4px 6px}
            #count{margin:10px 0;font-weight:600}
            footer{margin:15px 0;color:#465e6a;font-size:13px}
            @media print{.filters{display:none}.grid{max-height:none;overflow:visible}table{font-size:9px}td,th{white-space:normal;padding:3px}th{position:static}}
            </style>
            </head>
            <body>
            <main>
            <header><strong>QuantForge · Campagne de recherche</strong>
            <h1>{{{name}}}</h1>
            <p>Ensemble de la campagne · {{{Count(summary.Jobs)}}} exécutions · {{{Count(summary.Rows)}}} lignes de résultats</p></header>
            <dl>
            <div><dt>Complètes</dt><dd>{{{Count(summary.Complete)}}}</dd></div>
            <div><dt>Dont sans transaction</dt><dd>{{{Count(summary.NoTrades)}}}</dd></div>
            <div><dt>Incomplètes</dt><dd>{{{Count(summary.Incomplete)}}}</dd></div>
            <div><dt>En échec</dt><dd>{{{Count(summary.Failed)}}}</dd></div>
            </dl>
            <h2>Résultats par scénario</h2>
            <p>{{{scope}}} Sélectionnez un identifiant pour consulter le détail.</p>
            <noscript>Activez JavaScript pour consulter le tableau local.</noscript>
            <div class="filters">
            <label>Rechercher<input type="search" id="query" placeholder="Identifiant, contrat ou variante"></label>
            <label>Stratégie<select id="strategy"><option value="">Toutes</option></select></label>
            <label>État<select id="status"><option value="">Tous</option></select></label>
            <button type="button" id="reset">Réinitialiser</button>
            </div>
            <div id="count" role="status"></div>
            <div class="grid" tabindex="0" role="region" aria-label="Comparaison des scénarios">
            <table aria-label="Résultats filtrés"><thead><tr id="columns"></tr></thead><tbody id="results"></tbody></table>
            </div>
            <footer>Montants en USD. Le contexte indique la part de créneaux exploitables. Le tiret signale une donnée indisponible.
            Les mesures de drawdown dépendent de la fréquence d’observation du moteur. Les simulations ne constituent pas une validation prospective.</footer>
            </main>
            <script type="application/json" id="data">{{{JsonSerializer.Serialize(preview)}}}</script>
            <script>
            "use strict";
            const byId = id => document.getElementById(id);
            const rows = JSON.parse(byId("data").textContent);
            const stages = {Synthetic:"Synthétique", Historical:"Historique exploratoire", Unspecified:"Nature indéterminée"};
            const states = {Complete:"Complet", Incomplete:"Incomplet", Failed:"Échec"};
            const money = new Intl.NumberFormat("fr-FR",{minimumFractionDigits:2,maximumFractionDigits:4});
            const percent = new Intl.NumberFormat("fr-FR",{style:"percent",maximumFractionDigits:2});
            const yesNo = value => value ? "Oui" : "Non";
            const display = (value, format = String) => value == null || value === "" ? "—" : format(value);
            const columns = [
              ["Identifiant",r=>r.Id], ["Stratégie",r=>r.Metrics?.Strategy], ["État",r=>states[r.Status]],
              ["Instrument",r=>r.Metrics?.Instrument], ["Début",r=>r.Metrics?.Start,v=>v.slice(0,10)],
              ["Budget risque",r=>r.RiskBudgetUsd,money.format], ["Verrou",r=>r.DrawdownLimitEnabled,yesNo],
              ["Opérations",r=>r.Metrics?.Trades], ["Net USD",r=>r.Metrics?.NetUsd,money.format],
              ["Drawdown max.",r=>r.Metrics?.MaxDrawdownUsd,money.format], ["Contexte",r=>r.Metrics?.ContextFraction,percent.format]
            ];
            function append(parent, tag, text, className = "") {
              const el = document.createElement(tag);
              el.textContent = text;
              el.className = className;
              parent.append(el);
              return el;
            }
            function details(row) {
              const m = row.Metrics;
              return [
                ["Exécution", row.Job + " · " + row.Index + " · " + row.Command],
                ["Niveau de détail", row.Detail], ["Mesures identiques à l'essai d'origine", row.VerifiedJob],
                ["Variante", m?.Variant], ["Période", display(m?.Start) + " → " + display(m?.End)],
                ["Séances", m?.Sessions], ["Frais (USD)", display(m?.FeesUsd, money.format)],
                ["Créneaux prêts / prévus", m?.ReadySlots == null ? null : m.ReadySlots + " / " + m.ScheduledSlots],
                ["Paramètres de la variante", m?.Scenario == null ? null : JSON.stringify(m.Scenario)],
                ["Verrou déclenché", display(m?.DrawdownTriggered,yesNo)],
                ["Arrêt", m?.StopReason], ["Erreur", row.Error],
                ["Configuration SHA-256", row.ConfigSha256], ["Protocole SHA-256", row.ProtocolSha256],
                ["Sources SHA-256", row.SourceSha256], ["Rapport SHA-256", row.ReportSha256]
              ].filter(([,v])=>v != null && v !== "").map(([k,v])=>k+"   "+v).join("\n");
            }
            const query = byId("query"), strategy = byId("strategy"), statusFilter = byId("status");
            for (const value of [...new Set(rows.map(r=>r.Metrics?.Strategy).filter(Boolean))].sort())
              strategy.add(new Option(value,value));
            for (const [value,label] of Object.entries(states)) statusFilter.add(new Option(label,value));
            let sort = -1, direction = 1;
            columns.forEach(([label],i)=>{
              const th = append(byId("columns"),"th","",i>=5?"amount":"");
              th.scope = "col";
              append(th,"button",label).onclick = ()=>{
                direction = sort === i ? -direction : 1;
                sort = i;
                render();
              };
            });
            function render() {
              const term = query.value.trim().toLocaleLowerCase("fr");
              const visible = rows.filter(r=>(!strategy.value || r.Metrics?.Strategy===strategy.value)
                && (!statusFilter.value || r.Status===statusFilter.value)
                && [r.Id,r.Metrics?.Instrument,r.Metrics?.Variant].join(" ").toLocaleLowerCase("fr").includes(term));
              Array.from(byId("columns").children).forEach((th,i)=>{
                if (i===sort) th.setAttribute("aria-sort",direction===1?"ascending":"descending");
                else th.removeAttribute("aria-sort");
              });
              if (sort>=0) {
                const get = columns[sort][1];
                visible.sort((a,b)=>{
                  const x=get(a), y=get(b);
                  if (x==null || y==null) return Number(x==null)-Number(y==null);
                  return direction*(typeof x==="string" ? x.localeCompare(y,"fr",{numeric:true}) : x-y);
                });
              }
              byId("count").textContent = visible.length+" / "+rows.length+" lignes visibles";
              const body = byId("results");
              body.replaceChildren();
              visible.forEach(row=>{
                const tr = append(body,"tr","");
                columns.forEach(([,get,format],i)=>{
                  const value = get(row);
                  const cell = append(tr,"td",display(value,format),i>=5?"amount":"");
                  if (i===0) {
                    cell.replaceChildren();
                    const button = append(cell,"button",row.Id);
                    button.setAttribute("aria-expanded","false");
                    let extra;
                    button.onclick = ()=>{
                      if (extra) { extra.remove(); extra=null; }
                      else {
                        extra = document.createElement("tr");
                        tr.after(extra);
                        const info = append(extra,"td","","detail");
                        info.colSpan = columns.length;
                        append(info,"div",details(row));
                      }
                      button.setAttribute("aria-expanded",String(!!extra));
                    };
                  }
                  if (i===0) append(cell,"small",stages[row.Stage] ?? row.Stage);
                  if (i===1 && row.Metrics?.Variant) append(cell,"small",row.Metrics.Variant);
                  if (i===2) cell.classList.add(row.Status);
                  if (i===8 && value) cell.classList.add(value>0?"gain":"loss");
                });
              });
            }
            query.oninput = strategy.onchange = statusFilter.onchange = render;
            byId("reset").onclick = ()=>{query.value=strategy.value=statusFilter.value="";sort=-1;render();};
            render();
            </script>
            </body>
            </html>
            """;
    }
}
