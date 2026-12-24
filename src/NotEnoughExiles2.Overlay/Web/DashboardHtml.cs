namespace NotEnoughExiles2.Overlay.Web;

/// <summary>
/// Offline dashboard for live state, overlay settings and ordered display rules.
/// </summary>
internal static class DashboardHtml
{
    public const string Page = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>__APPNAME__ — Settings</title>
<style>
  :root{
    color-scheme:dark;
    --bg:#17191e; --panel:#1e2128; --panel2:#252931; --rail:#121419;
    --ink:#f2f1ed; --ink-dim:#b2b7c3; --ink-faint:#989fac; --line:#363a44; --line-soft:#2b2f37;
    --accent:#ffc58c; --selected:#392e27; --good:#7ed9b3; --border:var(--line);
    --magic:#9faeff; --rare:#ffe488; --unique:#ffa96d; --poi:var(--ink);
    --mono:Consolas,monospace; --gutter:clamp(20px,3vw,44px);
    font:14px/1.45 "Segoe UI Variable Text","Segoe UI",sans-serif;
    background:var(--bg); color:var(--ink); accent-color:var(--accent);
  }
  *{box-sizing:border-box;min-width:0;scrollbar-width:thin;scrollbar-color:#555c68 transparent}
  [hidden]{display:none!important}
  body{margin:0;height:100dvh;display:flex;flex-direction:column;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}
  h1,h2,h3,p{margin:0}
  button,input,select,textarea{
    font:inherit;font-size:13px;color:inherit;max-width:100%;border:1px solid #444955;
    border-radius:6px;padding:5px 9px;background:var(--rail);min-height:32px
  }
  input::placeholder,textarea::placeholder{color:var(--ink-faint)}
  button,select,input:is([type=checkbox],[type=range],[type=color]),summary{cursor:pointer}
  button{font-weight:500;background:var(--panel2);transition:background .12s,border-color .12s}
  button:hover:not(:disabled){background:#343a45;border-color:#697081}
  button:active:not(:disabled){background:#454b55}
  :disabled{cursor:default;opacity:.5}
  :focus-visible{outline:2px solid var(--accent);outline-offset:2px}
  input[type=checkbox]{margin:0;min-height:0;width:16px;height:16px;flex-shrink:0;vertical-align:middle}
  input[type=number]{width:90px;font:14px var(--mono);text-align:right;padding-inline:6px}
  input[type=color]{width:36px;padding:2px;flex:none}
  input[type=range]{width:110px;margin:0;padding:0}
  input[type=search]{flex:1 1 175px}
  .primary,.addbtn{background:var(--accent);border-color:transparent;color:#261c14;font-weight:600}
  :is(.primary,.addbtn):hover:not(:disabled){background:#ffdbb6}
  .on:not(.tab){color:var(--accent);background:var(--selected);border-color:#876043}
  .shell{flex:1;min-height:0;display:grid;grid-template-columns:238px minmax(0,1fr);grid-template-rows:auto 1fr;position:relative}
  nav{grid-row:1/-1;background:var(--rail);border-right:1px solid var(--line-soft);display:flex;flex-direction:column;min-height:0}
  .brand,header,.navfind,.navitem,.tab,.conn,#stats,.heading,.subnav{display:flex;align-items:center}
  .brand{gap:10px;height:72px;flex:none;padding:0 20px;font:600 19px "Bahnschrift","Segoe UI",sans-serif;letter-spacing:.1px}
  .brand span{color:var(--accent)}
  svg{display:block;width:17px;height:17px;flex:none}
  .brand svg,.navfind svg,.tab svg,#stats svg{stroke:currentColor;fill:none;stroke-width:1.6;stroke-linecap:round;stroke-linejoin:round}
  .brand svg{color:var(--accent);width:29px;height:29px;stroke-width:1.4}
  .navfind{position:relative;margin:0 13px 10px}
  .navfind svg,.navfind kbd{position:absolute;pointer-events:none;color:var(--ink-faint)}
  .navfind svg{left:10px;width:15px}
  kbd{font:12px var(--mono);color:var(--ink-dim);border:1px solid var(--line);border-radius:4px;padding:2px 4px}
  .navfind kbd{right:7px}
  #navSearch{padding-left:32px;background:var(--panel);height:35px;border-color:var(--line)}
  #navSearch:not(:placeholder-shown)+kbd{display:none}
  #navList{overflow:auto;min-height:0;padding:0 9px 14px;scroll-padding:8px}
  .navnone{color:var(--ink-dim);padding:16px}
  nav h2{color:var(--ink-faint);font-size:11px;text-transform:uppercase;letter-spacing:1.2px;font-weight:600;margin:17px 11px 6px}
  nav h2:first-child{margin-top:7px}
  .navitem{position:relative;border-radius:6px}
  .navitem:hover{background:#20232b}
  .navitem:has(.on){background:var(--selected)}
  .tab{flex:1;gap:10px;justify-content:flex-start;background:none;border:none;text-align:left;color:#c9cdd5;padding:6px 11px;font-size:13px;min-height:33px}
  .tab svg{color:var(--ink-faint)}
  .tab.on,.tab.on svg{color:var(--accent);font-weight:600}
  .tab:hover:not(:disabled){background:none;color:white}
  .navitem:has(.sw) .tab{padding-right:44px}
  .navitem .sw{position:absolute;right:9px;--size:15px}
  .sw{--size:20px;position:relative;display:inline-flex;align-items:center;cursor:pointer;flex:none;height:28px;width:calc(var(--size)*1.85)}
  .sw input[type=checkbox]{position:absolute;inset:0;width:100%;height:100%;opacity:0;z-index:1}
  .track,.knob{position:absolute;border-radius:50px;pointer-events:none}
  .track{width:100%;height:var(--size);background:#4b505c;border:1px solid #686e79}
  .knob{left:3px;background:#f2f3f5;width:calc(var(--size) - 6px);aspect-ratio:1;transition:transform .14s}
  .sw input:checked~.track{background:var(--accent);border-color:transparent}
  .sw input:checked~.knob{transform:translateX(calc(var(--size)*.85));background:#29211c}
  .sw input:focus-visible~.track{outline:2px solid var(--ink);outline-offset:3px}
  .sw:has(:disabled){opacity:.42}
  .sw:hover .track{filter:brightness(1.16)}
  header{gap:16px;min-height:72px;padding:12px var(--gutter);border-bottom:1px solid var(--line-soft)}
  h1{font:600 25px/1.25 "Segoe UI Variable Display","Segoe UI",sans-serif;letter-spacing:-.65px}
  .heading{gap:10px;flex:1}
  #mobileNav{display:none}
  .conn{gap:7px;font-size:12px;color:var(--ink-dim);flex:none}
  .dot{width:7px;height:7px;background:var(--ink-faint);border-radius:50%}
  .live .dot{background:var(--good)}
  #areaChip{font-size:13px;color:var(--ink-dim);text-align:right;max-width:30%}
  #stats{gap:7px;flex:none}
  #stats[aria-expanded=true]{border-color:var(--accent);color:var(--accent)}
  main{min-height:0;display:flex;flex-direction:column;container-type:inline-size}
  .subnav{flex-wrap:wrap;gap:0 20px;padding:0 var(--gutter);border-bottom:1px solid var(--line)}
  .subnav:empty{display:none}
  .subnav button{color:var(--ink-dim);background:none;border:none;border-radius:0;padding:12px 0;font-weight:600}
  .subnav button:hover:not(:disabled){color:white;background:none}
  .subnav button[aria-pressed=true]{color:var(--accent);box-shadow:inset 0 -2px var(--accent)}
  .view{flex:1;overflow:auto;min-height:0;padding:24px max(var(--gutter), (100% - 980px)/2) 32px;scroll-padding:14px}
  .group{margin-bottom:26px}
  h3,.sect{font-size:16px;font-weight:600;margin-bottom:10px;flex-wrap:wrap;letter-spacing:-.18px}
  .row,.kv,.grindctl,.gn,.gd,.vlabel{display:flex;align-items:center;justify-content:space-between;gap:12px}
  .row{padding:10px 0;border-bottom:1px solid var(--line-soft);min-height:47px}
  .row:hover{background:#ffffff03}
  .rl{flex:1;font-weight:500}
  small,.hint-row,.tag,.grindnote,.gm,.pickfoot,#ruleInfo,#logStatus{font-size:12.5px;color:var(--ink-dim);font-weight:400;line-height:1.5;letter-spacing:normal}
  small{display:block;margin-top:1px}
  p.hint-row:not(:empty){padding:7px 0}
  .hit{outline:1px solid var(--accent);outline-offset:3px;background:var(--selected)}
  .controls,.top,.ctl,.chips,.trow-ctl,.hpshared,.mcats,.drconds,.modedit,.modgroups,.pickhead,.pickkinds,.logTools{display:flex;align-items:center;gap:8px;flex-wrap:wrap}
  #atlasMatches{max-height:230px;overflow:auto}
  #atlasMatches button{display:flex;justify-content:space-between;align-items:center;text-align:left;width:100%;gap:8px;margin-bottom:3px;overflow-wrap:anywhere}
  #atlasMatches [aria-pressed=true]{color:#74d7ff;border-color:#74d7ff}
  #atlasMatches b{font-weight:500;white-space:nowrap}
  .chips{margin:6px 0 12px}
  .controls label,.hpshared label,.drflag,.iconpick,.catchip{display:inline-flex;align-items:center;gap:6px;max-width:100%}
  .controls label{flex-wrap:wrap}
  .hpshared,.hpgrid{margin-block:14px}
  .hpgrid{display:grid;grid-template-columns:30px 1fr repeat(3,minmax(0,1fr));align-items:center;gap:9px;max-width:540px}
  .hph,.drsel,.mcats-lbl,.opv{font-size:12px;color:var(--ink-dim)}
  .opv{width:36px;text-align:right;font-family:var(--mono)}
  .hpgrid input[type=number]{width:100%}
  .notice{position:absolute;z-index:4;right:16px;bottom:16px;color:var(--good);box-shadow:0 4px 24px #0005;background:var(--panel);padding:9px 16px;border:1px solid var(--line);border-radius:6px;pointer-events:none}
  .notice:empty{display:none}
  .error{color:#ffa6a1}
  dialog{background:var(--panel);color:inherit;border:1px solid var(--line);border-radius:10px;padding:20px;max-height:calc(100% - 24px);max-width:calc(100% - 24px);width:700px}
  dialog::backdrop{background:#06080c99}
  #session{margin:0 0 0 auto;max-height:100%;height:100%;width:375px;border-radius:0;padding:22px}
  #session h2{font-size:19px;flex:1}
  .sect{border-top:1px solid var(--line);margin-top:20px;padding-top:16px}
  .vital,.grindctl,.grindnote,.grindrow{margin-top:12px}
  .bar{margin-top:5px;height:5px;background:#393e48;border-radius:3px;overflow:hidden}
  .bar i{display:block;height:100%;background:#ff8981}
  .es i{background:#99e2e4}.mana i{background:#87b6ff}
  .kv,.gd{font-size:13px;padding:5px 0}
  .kv>span:first-child,.vlabel,.gd{color:var(--ink-dim)}
  .kv>span+span{text-align:right}
  .znotes{margin-top:10px;padding:12px;background:var(--rail);border-radius:6px;white-space:pre-line;font-size:13px}
  .zt,.gn{font-weight:600}
  .tally{display:grid;grid-template-columns:repeat(4,1fr);gap:4px;text-align:center}
  .tally .n{font:20px var(--mono)}.tally .l{color:var(--ink-dim);font-size:12px}
  .grindlist{max-height:260px;overflow:auto;overflow-wrap:anywhere}
  #grindCard .kv{overflow-wrap:anywhere}
  #grindCard summary{cursor:pointer;margin:12px 0}
  #grindFields{display:grid;grid-template-columns:1fr 1fr;font-size:13px}
  #grindCurrencies{width:100%;margin-top:5px}
  #ceLive .kv{border-bottom:1px solid var(--line-soft);padding:8px 0}
  #ceLive .kv span+span,.amono,.lmarea{font:13px var(--mono)}
  #ceLive .hint-row{padding-top:10px;font-weight:600}
  #ceLive .kv.fill{color:var(--good)}
  [data-view=console]{display:flex;flex-direction:column;gap:12px}
  #logLines{flex:1;overflow:auto;white-space:pre-wrap;background:#101217;border:1px solid var(--line);border-radius:6px;padding:14px;font:13px/1.6 var(--mono)}
  #logLines:empty:before{content:"Waiting for session output…";color:var(--ink-dim)}
  #ruleInfo{margin:12px 0}
  #routeList{margin:12px 0;max-height:230px;overflow:auto;background:var(--rail);padding:6px;border-radius:6px;color:var(--ink-dim)}
  #routeList button{width:100%;display:flex;align-items:center;gap:12px;border:0;text-align:left;background:none}
  #routeList button:hover{background:var(--panel2)}
  #routeList small{margin-left:auto}
  #routeList b{width:20px;flex:none;text-align:center;border:1px solid var(--line);border-radius:4px;height:20px}
  #routeList button[aria-pressed=true]{color:var(--ink);background:var(--panel)}
  #routeList [aria-pressed=true] b{border-color:currentColor}
  .mechrow{border:1px solid var(--line);background:var(--panel);border-radius:7px;margin:12px 0;padding:14px}
  .drrow{padding:0;margin:0;border:0;border-top:1px solid var(--line);background:none;border-radius:0}
  .drrow.open{background:var(--panel);border-radius:7px}
  .drhead{display:grid;grid-template-columns:auto auto 22px 1fr auto auto auto;gap:9px;align-items:center;padding:10px 6px;cursor:pointer}
  .drhead:hover,.lmrow:hover,.hlrow:hover{background:#ffffff06}
  .drhead .sw{--size:17px}
  .drnm{font-weight:600}
  .drsum{display:block;font:12px/1.5 var(--mono);color:var(--ink-faint);margin-top:2px}
  .off .drnm{color:var(--ink-dim)}
  .drbadge,.lmbadge,.pickbadge{display:inline-block;padding:2px 5px;color:var(--good);background:#203432;border-radius:4px;font-size:11px;margin:2px}
  .hide,.sup .lmbadge{color:#ffaaa3;background:#492b2b}
  .drhead button,.achipx,.modterm button{border:none;background:none;min-height:26px;padding:3px 6px;color:var(--ink-dim)}
  .ordbtn{font-size:11px}
  .drord{display:flex;grid-column:6}
  .dr-del{grid-column:7}
  .dr-del:hover:not(:disabled),.delbtn:hover:not(:disabled){color:#ffa6a1}
  .filtered .drord,.hideon .drswatch svg{display:none}
  .drbody{padding:0 15px 15px}
  .ruleFields{display:grid;grid-template-columns:1fr 2fr;gap:10px;font-size:13px}
  .drbody h4{margin:14px 0 6px;font-size:13px}
  .mname{flex:1 1 120px}
  .matchin{width:100%;margin-top:7px}
  .mcats,.drconds,.ctl,.modedit,.modgroups{margin-top:10px}
  .catchip,.modgroup,.modterm{font-size:12px;border:1px solid var(--line);padding:5px 7px;border-radius:5px;cursor:pointer}
  .modgroup.active{border-color:var(--accent)}
  .modterm{display:inline-block;background:var(--rail);padding:1px 5px}
  .modedit .matchin{flex:1 1 200px;margin:0}
  .drsel{flex:1 1 85px}
  .drsel select{display:block;width:100%;padding-inline:4px;margin-top:3px}
  .iconpick{max-width:175px}
  #iconPop{display:none;position:fixed;z-index:5;overflow:auto;width:min(410px,95vw);max-height:min(350px,70vh);padding:10px;background:var(--panel);border:1px solid var(--line);border-radius:8px;box-shadow:0 8px 32px #0007}
  #iconPop.open{display:block}
  .ipop-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(70px,1fr));gap:5px}
  .ipop-cell svg{margin:0 auto 4px}
  .ipop-cell.sel{color:var(--accent);border-color:var(--accent)}
  .picklist{max-height:50vh;overflow:auto;margin-block:12px}
  .pickrow{width:100%;display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin-bottom:4px;text-align:left}
  .picksub,.lmpath{color:var(--ink-dim);font:12px var(--mono)}
  .empty,.pickempty{padding:25px;text-align:center;color:var(--ink-dim)}
  .lmrow{display:grid;grid-template-columns:auto 90px 1fr 1.5fr auto;align-items:center;gap:9px;padding:9px 0;border-top:1px solid var(--line)}
  #lmList{max-height:55vh;overflow:auto;scroll-padding:5px;padding:3px}
  .atlasRule{display:grid;grid-template-columns:68px 52px 52px 1fr 55px 120px;gap:12px;padding:9px;align-items:center;font-size:13px}
  .atlasRule input{justify-self:center}
  .atlasRule [data-sort]{cursor:pointer;padding:0;min-height:22px;font:inherit;background:none;border:0;text-align:left}
  .atlasGroup{display:grid;grid-template-columns:130px 42px 1fr auto;gap:8px;padding:8px 0}
  #atlasActive{max-height:120px;overflow:auto}
  .achip{display:inline-flex;align-items:center;gap:4px;margin:2px;padding:0 5px;border-radius:5px;background:var(--panel2);font-size:12px}
  #expStepsTbl{overflow-wrap:normal}
  #expStepsTbl td,#expStepsTbl th{padding:5px}
  @container(max-width:600px){
    .view{padding:15px 16px 24px}
    .subnav{gap:0 14px;padding:0 16px}
    .subnav button{padding:8px 0}
    .row{gap:8px;flex-wrap:wrap}
    .row .rl{flex-basis:45%}
    .ruleFields{grid-template-columns:1fr}
    .drhead{grid-template-columns:auto auto 1fr auto;gap:4px}
    .drswatch{display:none}
    .drbadges{grid-row:2;grid-column:3}
    .drbadges:empty{display:none}
    .drord{grid-row:2;grid-column:4}
    .dr-del{grid-row:1;grid-column:4}
    .atlasRule{grid-template-columns:58px 42px 42px 1fr 43px;gap:3px;padding:7px 4px}
    .atlasRule>:last-child{grid-column:4/-1}
    .atlasGroup,.lmrow{grid-template-columns:1fr auto}
    .lmlabel{grid-column:1/-1}
    .hpgrid{gap:4px;grid-template-columns:20px 51px 1fr 40px 1fr}
    .hpgrid input[type=number]{padding-inline:2px}
    .hpgrid input::-webkit-inner-spin-button{appearance:none}
  }
  @media(min-width:691px){
    .tab{min-height:clamp(27px,calc((100dvh - 211px)/21),36px);padding-block:3px}
    .navitem .sw{height:25px}
    nav h2{margin-block:12px 4px}
    .brand{height:60px}
    .navfind{margin-bottom:5px}
    #navList{padding-bottom:5px}
  }
  @media(max-width:950px){.shell{grid-template-columns:218px minmax(0,1fr)}#areaChip{display:none}.tab{font-size:12.5px;gap:7px}}
  @media(max-width:690px){
    .shell{grid-template-columns:100%;grid-template-rows:auto auto 1fr}
    nav{grid-row:auto;border:none;position:relative}
    .brand,.heading{display:none}
    .navfind{margin:8px 12px}
    #navList{display:none;position:absolute;top:100%;background:var(--rail);width:100%;max-height:65vh;z-index:3;box-shadow:0 16px 20px #0005}
    nav:focus-within #navList{display:block}
    #mobileNav{display:block;flex:1;font-size:14px;font-weight:600}
    header{padding:9px 12px;min-height:0;gap:10px}
    #stats svg{display:none}
  }
  @media(max-height:550px){.brand,header{min-height:48px;height:48px}.view{padding-block:12px}}
  @media(prefers-reduced-motion:reduce){*{transition:none!important}}
</style>
</head>
<body>
<div id="updateBanner" hidden style="display:flex;align-items:center;flex-wrap:wrap;gap:10px;padding:9px 16px;background:#e0b341;color:#1a1400;font-weight:600">
  <span id="updateMsg" role="status"></span>
  <button id="updateNow" hidden style="color:var(--ink)">Update now</button>
  <a id="updateDownload" target="_blank" rel="noopener" style="margin-left:auto;color:inherit">Download &rarr;</a>
</div>
<div class="shell">
  <nav aria-label="Features">
    <div class="brand">
      <svg viewBox="0 0 28 28" aria-hidden="true"><path d="M25 14A11 11 0 1 1 14 3M20 14a6 6 0 1 1-6-6m0 6L24 4M14 1v4M1 14h4M14 23v4m9-13h4"/><circle cx="14" cy="14" r="1.5" fill="currentColor"/></svg>
      <div>NotEnough<span>Exiles2</span></div>
    </div>
    <div class="navfind">
      <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10" cy="10" r="7"/><path d="m15 15 6 6"/></svg>
      <input type="search" id="navSearch" placeholder="Find settings" aria-label="Search features and settings"><kbd>Ctrl F</kbd>
    </div>
    <div id="navList"></div>
  </nav>
  <header>
    <div class="heading"><h1 class="pageTitle" tabindex="-1"></h1></div>
    <select id="mobileNav" aria-label="Dashboard page"></select>
    <div id="areaChip"></div>
    <div class="conn" id="conn"><span class="dot"></span><span id="connTxt">Connecting</span></div>
    <button id="stats" aria-controls="session" aria-expanded="false">
      <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 12h5l3-8 4 16 3-8h5"/></svg>Session
    </button>
  </header>
  <dialog id="session" aria-label="Session">
      <div class="top"><h2>Character</h2><button id="closeSession" aria-label="Close session">Close</button></div>
      <p class="hint-row" id="sessionStatus"></p>
      <div class="vital">
        <div class="vlabel"><span>Life</span><span class="num" id="hpNum">—</span></div>
        <div class="bar hp"><i id="hpBar" style="width:0"></i></div>
      </div>
      <div class="vital">
        <div class="vlabel"><span>Energy Shield</span><span class="num" id="esNum">—</span></div>
        <div class="bar es"><i id="esBar" style="width:0"></i></div>
      </div>
      <div class="vital">
        <div class="vlabel"><span>Mana</span><span class="num" id="mpNum">—</span></div>
        <div class="bar mana"><i id="mpBar" style="width:0"></i></div>
      </div>

      <div class="sect">Current zone</div>
      <div class="kv"><span>Area</span><span id="kAreaName">—</span></div>
      <div class="kv"><span>Area code</span><span id="kArea">—</span></div>
      <div class="kv"><span>Act / Level</span><span id="kAlvl">—</span></div>
      <div class="kv"><span>Map open</span><span id="kMap">—</span></div>
      <div id="zoneNotes" class="znotes" hidden></div>

      <div class="sect">Area counts</div>
      <div class="tally">
        <div class="t"><div class="n" id="cEnt">0</div><div class="l">Entities</div></div>
        <div class="t"><div class="n" id="cPoi">0</div><div class="l">POIs</div></div>
        <div class="t"><div class="n" id="cMon">0</div><div class="l">Monsters</div></div>
        <div class="t"><div class="n" id="cLm">0</div><div class="l">Landmarks</div></div>
      </div>

      <div id="monoCard" hidden>
        <div class="sect">Monolith Rewards</div>
        <div id="monoList" class="znotes" style="display:block"></div>
      </div>

      <div id="grindCard">
        <div class="sect">Map grind</div>
        <div class="grindctl">
          <label class="sw" title="Track map visits (experimental, off by default)"><input type="checkbox" id="grindToggle" aria-label="Map grind tracker"><span class="track"></span><span class="knob"></span></label>
          <button class="chip" id="grindReset" type="button">New session</button>
        </div>
        <div class="grindctl">
          <span class="grindnote" style="margin-top:0">Show in-game HUD<small>Hidden over panels and the Atlas.</small></span>
          <label class="sw" title="Show in-game map grind HUD"><input type="checkbox" id="grindHudToggle" aria-label="Show in-game map grind HUD"><span class="track"></span><span class="knob"></span></label>
        </div>
        <details>
          <summary>HUD fields and position</summary>
          <div class="controls" id="grindFields"></div>
          <label class="grindctl">Position<select id="grindPosition"><option value="BottomLeft">Bottom left</option><option value="AboveExperience">Above experience bar</option></select></label>
          <label class="grindctl">Value unit<select id="grindUnit"><option>Auto</option><option>Divine</option><option>Exalted</option><option>Chaos</option></select></label>
          <label class="grindnote">Up to three currencies, comma-separated
            <input id="grindCurrencies" maxlength="196" placeholder="Divine Orb, Exalted Orb">
          </label>
        </details>
        <div class="grindnote">Collected estimates net bag changes confirmed twice in maps. Spending and dropping items reduce the total. Town and hideout changes are excluded. Kills are observed within read range.</div>
        <div id="grindSummary" class="grindsum"></div>
        <label class="grindctl">Map lists<select id="grindOrder"><option value="recent">Recent first</option><option value="value">Best collected first</option></select></label>
        <div id="grindMaps" class="znotes grindlist" hidden></div>
        <div id="grindTop" class="znotes grindlist" hidden></div>
        <div class="sect">Map history</div>
        <small>Last 500 maps left or saved on exit. Earlier sessions retain their saved prices.</small>
        <div id="grindHistoryStats"></div>
        <div id="grindHistory" class="znotes grindlist" hidden></div>
        <div class="grindctl">
          <button type="button" id="grindClear">Clear history</button>
          <button type="button" id="grindCancel" hidden>Cancel</button>
        </div>
        <small role="status" id="grindError" class="error"></small>
      </div>

  </dialog>
  <main>
    <div class="subnav" role="group" aria-label="Page sections"></div>
      <section class="view" data-view="filters">
          <div class="group" id="mechanicOptions" hidden><h3>Map markers</h3>
            <div class="row" data-page="abyss" hidden><div class="rl">Remember Abyss markers<small>Retain observed pits, cracks and depths entrances until leaving the area; display rules still apply</small></div>
              <label class="sw"><input type="checkbox" data-set="rememberAbyssMarkers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row" data-page="battlefield" hidden><div class="rl">Battlefield advisor<small>Suggest troop placement from enemy traits, tags and resistances (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="battlefieldAdvisorEnabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row" data-page="battlefield" hidden><div class="rl">Reserve siege slot<small>Reserve B3 for siege in the placement plan</small></div>
              <label class="sw"><input type="checkbox" data-set="battlefieldReserveSiege"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row" data-page="ritual" hidden><div class="rl">Ritual grind<small>One continuous route: the map boss first, then every reachable ritual altar. Killed bosses and completed altars disappear from the route.</small></div><label class="sw"><input type="checkbox" data-ar="ritualGrind"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row" id="lootRow"><div class="rl">Include in ground loot pricing<small>Uses the global pricing and ground loot settings.</small></div>
              <label class="sw"><input type="checkbox" id="lootToggle"><span class="track"></span><span class="knob"></span></label>
            </div>
          </div>
          <div id="mechanicCards">
          <div class="group" data-page="stash" hidden>
            <h3>Value estimates</h3>
            <div class="row"><div class="rl">Show value<small>Estimate the value of visible stash items and backpack contents</small></div>
              <label class="sw"><input type="checkbox" data-sv="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Value on each item</div><label class="sw"><input type="checkbox" data-sv="showSlotLabels"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Totals and top items</div><label class="sw"><input type="checkbox" data-sv="showPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Include inventory</div><label class="sw"><input type="checkbox" data-sv="includeInventory"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Total over seen tabs<small>Adds up every stash tab you opened since entering this area</small></div><label class="sw"><input type="checkbox" data-sv="showSeenTotal"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Minimum label value (Ex)</div><input class="numin" type="number" step="0.1" min="0" data-sv="minLabelEx"></div>
            <div class="row"><div class="rl">Highlight threshold (Ex)</div><input class="numin" type="number" step="1" min="0" data-sv="highlightMinEx"></div>
            <div class="row"><div class="rl">Gold at 1 Divine<small>Use the current Divine rate for stash and inventory stacks. The Ex threshold applies if the rate is unavailable.</small></div>
              <label class="sw"><input type="checkbox" data-sv="highlightAtDivine"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Top items</div><input class="numin" type="number" step="1" min="1" max="15" data-sv="topCount"></div>
            <p class="hint-row">Totals cover the visible items of the open tab. A partial read is marked in the panel. Click its title to collapse it.</p>
          </div>
          <div class="group" data-page="campaign" hidden>
            <h3>Auto-Radar</h3>
            <div class="row"><div class="rl">Automatic routes<small>Includes room and community objectives; updates as targets are discovered</small></div><label class="sw"><input type="checkbox" data-ar="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Exits &amp; entrances</div><label class="sw"><input type="checkbox" data-ar="transitions"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Bosses</div><label class="sw"><input type="checkbox" data-ar="bosses"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Waypoints</div><label class="sw"><input type="checkbox" data-ar="waypoints"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Checkpoints</div><label class="sw"><input type="checkbox" data-ar="checkpoints"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Campaign rewards<small>Passives, permanent bonuses and quest rewards</small></div><label class="sw"><input type="checkbox" data-ar="rewards"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Mechanics</div><label class="sw"><input type="checkbox" data-ar="mechanics"><span class="track"></span><span class="knob"></span></label></div>

            <p class="hint-row">Manual route choices remain available. <span data-hk-label="clearTargets">F7</span> clears routes in the current instance; toggling Auto-Radar or Ritual grind again resumes discovery.</p>
          </div>
      <section data-page="expedition" hidden>
          <div class="group" data-part="Planner">
            <h3 class="top">Explosive planner
              <span class="tag" id="expStatus">Checking encounter…</span>
              <span class="controls" style="margin-left:auto">
                <button class="primary" id="expStart">Start search</button>
                <button id="expStop" hidden>Stop</button>
                <button id="expClear">Clear</button>
              </span>
            </h3>
            <div class="row"><div class="rl">Prices only<small>Show reward values without a route or recipe advice.</small></div>
              <label class="sw"><input type="checkbox" aria-label="Prices only" data-exp="pricesOnly"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Rune goal<small id="expGoalHint"></small></div>
              <select class="numin" style="width:155px" aria-label="Rune goal" data-exps="goal">
                <option value="Current">Current behaviour</option>
                <option value="BestRunes">Best runes first</option>
                <option value="MostMoney">Most money</option>
                <option value="FewestRunes">Fewest runes first</option>
              </select></div>
            <p class="hint-row" id="expRouteHint">Calculate before placing explosives. Green marks the next charge. Avoid red X markers. Open Runeshape Combinations for recipe advice and check gold borders before rerolling.</p>
            <div id="expSummary" class="controls" style="margin:6px 0 10px;gap:10px;flex-wrap:wrap"></div>
            <div id="expStepsWrap" hidden>
              <div style="font-size:12px;opacity:.75;margin:6px 0 4px" id="expScoreHdr"></div>
              <div style="overflow-x:auto"><table id="expStepsTbl" style="width:100%;border-collapse:collapse;font-size:12px;font-family:monospace"></table></div>
            </div>
            <div id="expValues" class="hint-row" style="overflow-wrap:anywhere"></div>
            <div id="expRemnantsWrap" hidden style="margin-top:10px">
              <div style="font-size:12px;opacity:.75;margin-bottom:4px">Remnant modifiers have no individual market price.</div>
              <div id="expRemnantsList" style="display:grid;grid-template-columns:repeat(auto-fill,minmax(min(290px,100%),1fr));gap:6px;font-size:11px"></div>
            </div>
          </div>

          <div class="group" data-part="Planner">
            <h3>Dangerous remnants <span class="tag"> · avoided by planner &amp; marked with a red X</span></h3>
            <p class="hint-row">Toggle mods that brick or threaten your build. Highlighted with a dot when present in your current Expedition.</p>
            <div id="expDangerChips" class="controls" style="flex-wrap:wrap;gap:6px;margin-top:6px"></div>
          </div>

          <div class="group" data-part="Overlay">
            <h3>Overlay &amp; Explosives</h3>
            <div class="row"><div class="rl">Enable Expedition overlay</div>
              <label class="sw"><input type="checkbox" data-exp="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Planned explosive circles<small>Purple blast rings for suggested placements</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="plannedCircleColor"><label class="sw"><input type="checkbox" data-exp="showPlannedCircles"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Placed explosive circles<small>Live blast rings for charges you placed</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="placedCircleColor"><label class="sw"><input type="checkbox" data-exp="showPlacedCircles"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Merge overlapping circles<small>Draw outer perimeter only</small></div>
              <label class="sw"><input type="checkbox" data-exp="mergeOverlappingCircles"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Pathing in 3D world<small>Connect Detonator &rarr; #1 &rarr; #N</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="worldPathColor"><label class="sw"><input type="checkbox" data-exp="showPathInWorld"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Pathing on large map</div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="mapPathColor"><label class="sw"><input type="checkbox" data-exp="showPathOnMap"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Red X on bricking remnants<small>Shows why the path curves away</small></div>
              <label class="sw"><input type="checkbox" data-exp="showWarningRemnants"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide A* nav lines in Grand Expeditions<small>Keeps monolith reward values visible without path clutter</small></div>
              <label class="sw"><input type="checkbox" data-exp="hideNavPathsInExpedition"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Calculate path hotkey<small>Starts the read-only explosive planner during an active Expedition</small></div>
              <select class="numin" style="width:100px" data-exps="calculateHotkey">
                <option value="None">None</option><option value="F1">F1</option><option value="F2">F2</option>
                <option value="F3">F3</option><option value="F4">F4</option><option value="F5">F5</option>
                <option value="Insert">Insert</option><option value="Home">Home</option><option value="End">End</option>
                <option value="PageUp">PageUp</option><option value="PageDown">PageDown</option><option value="Pause">Pause</option>
                <option value="Numpad0">Numpad0</option><option value="Numpad1">Numpad1</option><option value="Numpad2">Numpad2</option>
                <option value="Numpad3">Numpad3</option><option value="Numpad4">Numpad4</option><option value="Numpad5">Numpad5</option>
                <option value="Numpad6">Numpad6</option><option value="Numpad7">Numpad7</option><option value="Numpad8">Numpad8</option><option value="Numpad9">Numpad9</option>
              </select></div>
          </div>
          <div class="group" data-part="Advanced">
            <h3>Planner overrides</h3>
            <div class="row"><div class="rl">Explosives override<small>0 = auto-read from HUD</small></div>
              <input class="numin" type="number" step="1" min="0" max="40" data-expn="explosivesOverride"></div>
            <div class="row"><div class="rl">Radius override (grid)<small>0 = auto (map 28 / logbook 34 + area %)</small></div>
              <input class="numin" type="number" step="1" min="0" max="200" data-expn="radiusOverrideGrid"></div>
            <div class="row"><div class="rl">Range override (grid)<small>0 = auto (map 90 / logbook 108 + area %)</small></div>
              <input class="numin" type="number" step="1" min="0" max="300" data-expn="rangeOverrideGrid"></div>
            <div class="row"><div class="rl">Search time (seconds)</div>
              <input class="numin" type="number" step="0.5" min="0.5" max="30" data-expn="maxSearchSeconds"></div>
            <div class="row"><div class="rl">Search threads</div>
              <input class="numin" type="number" step="1" min="1" max="4" data-expn="searchThreads"></div>
          </div>

          <div class="group" data-part="Weights">
            <h3>Target Weights</h3>
            <div class="row"><div class="rl">Goal<small>Preset for the nine target weights</small></div>
              <div class="controls" id="expGoals">
                <button class="chip" data-expgoal="Balanced">Balanced</button>
                <button class="chip" data-expgoal="Currency">Currency</button>
                <button class="chip" data-expgoal="Logbooks">Logbooks</button>
                <button class="chip" data-expgoal="Maps">Maps</button>
                <button class="chip" data-expgoal="Uniques">Uniques</button>
                <span class="tag" id="expGoalCustom" hidden>Custom</span>
              </div></div>
            <div class="row"><div class="rl">Monolith value weight (per 1 ex)<small>Grand Expeditions also prioritize distinct spread runes and rewards worth at least 1 Divine</small></div><input class="numin" type="number" step="0.1" min="0" max="10" data-expn="monolithExWeight"></div>
            <div class="row"><div class="rl">Runic Monster (map)</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="runicMonsterWeight"></div>
            <div class="row"><div class="rl">Runic Monster (logbook)</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="runicMonsterLogbookWeight"></div>
            <div class="row"><div class="rl">Normal Monster</div><input class="numin" type="number" step="0.1" min="0" max="10" data-expn="normalMonsterWeight"></div>
            <div class="row"><div class="rl">Currency Chest<small>Only gold currency icons get a +24 route bonus. Set to 0 to ignore both tiers.</small></div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestCurrencyWeight"></div>
            <div class="row"><div class="rl">League / Artifact Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestLeagueWeight"></div>
            <div class="row"><div class="rl">Waystone / Map Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestMapsWeight"></div>
            <div class="row"><div class="rl">Unique Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestUniquesWeight"></div>
            <div class="row"><div class="rl">Other Chests</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestOtherWeight"></div>
            <div class="row"><div class="rl">Logbook Cave (Runic &times; / Artifact &times;)</div>
              <span class="trow-ctl"><input class="numin" type="number" step="1" min="0" max="20" data-expn="logbookCaveRunicMul" style="width:54px"><input class="numin" type="number" step="1" min="0" max="20" data-expn="logbookCaveArtifactMul" style="width:54px"></span></div>
            <div class="row"><div class="rl">Logbook Boss (Runic &times;)</div><input class="numin" type="number" step="1" min="0" max="30" data-expn="logbookBossRunicMul"></div>
            <div class="controls" style="margin-top:10px">
              <button class="chip" id="expReset">Reset Defaults</button>
            </div>
          </div>

          <div class="group" data-part="Weights">
            <h3>Rune scores <button class="chip" id="expRuneReset">Reset rune scores</button></h3>
            <p class="hint-row">Grand Expedition recipes only. Multiply each rune score by 0 to 5. Use 1 for the usual score or 0 to ignore its value. Most money ignores rune scores.</p>
            <div id="expRunes" style="display:grid;grid-template-columns:repeat(auto-fill,minmax(min(175px,100%),1fr));gap:8px"></div>
          </div>

          <div class="group" data-part="Modifiers">
            <h3>Remnant Upside Modifiers <span class="tag"> · Multiplier &times; (1 + Increase) applied to same &amp; later explosives</span></h3>
            <div id="expUpsideTable" style="display:grid;grid-template-columns:repeat(auto-fill,minmax(min(300px,100%),1fr));gap:8px;margin-top:6px"></div>
          </div>
      </section>

          <div class="group" data-page="monolith" hidden>
            <h3>Monolith Rewards <span class="tag"> · expedition</span></h3>
            <div class="row"><div class="rl">Price rewards<small>Read and price runeshape rewards using the recovered 1.0 rune layout. Unknown anchors produce no predictions.</small></div>
              <label class="sw"><input type="checkbox" data-mono="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Min value to show / auto-path<small>Hide the monolith entirely (icon, panel, auto-nav) below this (Ex). 0 = show every monolith</small></div>
              <input class="numin" type="number" step="1" min="0" data-mono="minValueEx"></div>
            <div class="row"><div class="rl">Highlight threshold<small>Green value tier at or above this (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-mono="highlightMinEx"></div>
            <div class="row"><div class="rl">Hide collected<small>Drop monoliths whose reward was already claimed</small></div>
              <label class="sw"><input type="checkbox" data-mono="hideCollected"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show reward panel<small>The in-overlay nearby-monolith reward list</small></div>
              <label class="sw"><input type="checkbox" data-mono="showPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show map label<small>Draw value + top reward at the icon</small></div>
              <label class="sw"><input type="checkbox" data-mono="showMapLabel"><span class="track"></span><span class="knob"></span></label></div>
          </div>

          <div class="group" data-page="exchange" hidden>
            <h3>Market overlay</h3>
            <div class="row"><div class="rl">Exchange guide<small>Show current orders and whole-lot fills while the exchange is open.</small></div>
              <label class="sw"><input type="checkbox" data-ce="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Max rows<small>Displayed ladder rows per side; fill and depth use the untrimmed ladder (up to 64 tiers)</small></div>
              <input class="numin" type="number" step="1" min="1" max="64" data-ce="maxRows"></div>
            <p class="hint-row">Fills use your in-game quantity. Reverse orders are for comparison only. Fees and gold costs are excluded.</p>
          </div>
          <div class="group" data-page="exchange" hidden>
            <h3>Live orders</h3>
            <div id="ceLive"><div class="hint-row">Open the Currency Exchange to inspect the live ladder, fill and depth.</div></div>
          </div>
          <div class="group" data-page="ritual" hidden>
            <h3>Crux grinder</h3>
            <div class="row"><div class="rl">Plan the best Crux route<small>Numbers every Crux of Nothingness on the Atlas so you reach the most of them with the fewest maps. Shows only this route and marks the map to run next. Other automatic Atlas routes are hidden meanwhile.</small></div>
              <label class="sw"><input type="checkbox" data-set="atlasCruxGrinder"><span class="track"></span><span class="knob"></span></label></div>
            <p class="hint-row">The game only loads the Atlas around your view. Pan across it once to find more Crux. They stay in the plan until you close the overlay.</p>
            <p class="hint-row" id="cruxStatus" role="status"></p>
            <div id="cruxStops"></div>
          </div>
          <div class="group" data-page="ritual" hidden>
            <h3>Ritual Reward Advisor <span class="tag"> · experimental &middot; read-only</span></h3>
            <div class="row"><div class="rl">Reward advice<small>Mark rewards to Take, Defer or Check on the open Favours page and show a tribute and reroll summary; cheap rewards stay unmarked</small></div>
              <label class="sw"><input type="checkbox" data-ra="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Tribute reserve<small>Kept after buying and rerolling so a late Headhunter or Mageblood can still be deferred; ignored when no rerolls remain</small></div>
              <input class="numin" type="number" step="50" min="0" data-ra="reserveTribute"></div>
            <div class="row"><div class="rl">Good value per tribute (Ex)<small>Minimum Exalted per tribute to Take</small></div>
              <input class="numin" type="number" step="0.001" min="0" data-ra="minValuePerTributeEx"></div>
            <div class="row"><div class="rl">Minimum unique value (Ex)<small>Cheaper uniques get no price or label; Headhunter and Mageblood always show</small></div>
              <input class="numin" type="number" step="10" min="0" data-ra="minUniqueEx"></div>
            <div class="row"><div class="rl">Minimum value for other rewards (Ex)<small>Per stack; cheaper rewards get no price or label</small></div>
              <input class="numin" type="number" step="5" min="0" data-ra="minValueEx"></div>
            <div class="row"><div class="rl">Valuable defer minimum (Ex)<small>Defer unaffordable or preferred-reserve-blocked rewards at or above this value</small></div>
              <input class="numin" type="number" step="1" min="0" data-ra="valuableMinEx"></div>
            <p class="hint-row">Order: secure Headhunter or Mageblood, take or defer the marked rewards, then reroll while the reserve lasts. Clear all altars first. The advisor never sends game input. Missing prices, costs, quotes or rerolls show CHECK, and missing defer fees hint &ldquo;Open Defer to check fees&rdquo;.</p>
          </div>
          </div>
          <div class="group" data-part="Rules" id="ruleCard">
            <div class="controls">
              <input type="search" id="ruleSearch" aria-label="Search rules" placeholder="Search rules or metadata">
              <button class="primary" id="drAdd" disabled>+ Blank rule</button>
              <button id="drPick" disabled>+ From game data</button>
            </div>
            <div id="ruleInfo"></div>
            <div id="drList"></div>
          </div>
          <div class="group" data-part="Hidden entities">
            <h3 id="hiddenTitle">Hidden entities</h3>
            <div class="hint-row">Exclude matching metadata from the overlay, entity list and routes before rules run. Use * or ? as wildcards.</div>
            <div id="hideList" class="controls" style="margin:8px 0 14px"></div>
            <div class="controls" style="margin:0">
              <input type="search" id="hidePattern" placeholder="pattern or glob to hide (e.g. AbyssCrack, *Daemon*)">
              <button class="addbtn" id="hideAdd" style="width:auto;margin:0;padding:8px 16px">+ Hide</button>
            </div>
          </div>
      </section>

      <section class="view" data-view="landmarks" hidden>
          <div class="group">
            <h3>Map labels</h3>
            <p class="hint-row">Rename or hide map labels, add your own or share a corrected list. Change marker appearance with a Tile rule in Display rules.</p>
            <div class="controls" style="margin:6px 0 12px">
              <input type="search" id="lmSearch" placeholder="filter by area / tile / label…">
              <button class="chip on" id="lmAreaOnly">This area only</button>
              <span style="flex:1"></span>
              <button class="addbtn" id="lmImport" style="width:auto;margin:0;padding:8px 14px">Import…</button>
              <button class="addbtn" id="lmExport" style="width:auto;margin:0;padding:8px 14px">Export</button>
            </div>
            <div id="lmList"></div>
            <div class="mechrow">
              <div class="top">
                <input class="mname" id="lmArea" placeholder="area (e.g. P2_3, or *)" style="max-width:150px">
                <input class="mname" id="lmPat" placeholder="tile path / pattern">
                <input class="mname" id="lmLabel" placeholder="label">
                <button class="addbtn" id="lmAdd" style="width:auto;margin:0;padding:8px 16px">+ Add</button>
              </div>
            </div>
          </div>
      </section>

      <section class="view" data-view="atlas" hidden>
          <div class="group" data-part="Targets">
            <h3><label for="atlasFind">Find a map</label></h3>
            <div class="controls">
              <input type="search" id="atlasFind" maxlength="96" placeholder="Map name or content" autocomplete="off">
              <button id="atlasFindClear">Clear</button>
            </div>
            <p class="hint-row" id="atlasFindStatus" role="status"></p>
            <div id="atlasMatches"></div>
            <h3 class="top" style="margin-top:16px">Map targets
              <span class="tag" id="atlasStatus">&mdash;</span>
              <span style="flex:1"></span>
              <button class="chip" id="atlasRefresh" title="Re-read the open Atlas">&#8635; Refresh</button>
              <button class="chip" id="atlasHelp" title="How it works" style="width:28px;padding:6px 0;text-align:center">?</button>
            </h3>

            <div id="atlasHelpBox" hidden class="hint-row" style="margin:0 0 10px;padding:9px 11px;border:1px solid var(--line);border-radius:6px;line-height:1.6">
              Open the Atlas in-game, then <b>Refresh</b>. Each row is a map type or rolled content read from memory.
              Click a row to highlight matching maps. Route draws a path independently.
              Off-screen arrows can follow highlights or use the Arrow column. Switching modes keeps your custom list.
              Click any column header to sort.
              Hover a tile in-game + press <b data-hk-label="atlasPick">F10</b> to inspect it.
            </div>

            <!-- quick presets -->
            <div class="controls" id="atlasPresets" style="gap:6px;margin:0 0 8px;flex-wrap:wrap">
              <span class="hint-row" style="margin-right:2px">Quick&nbsp;set:</span>
              <button class="chip" data-preset="castles">Castles</button>
              <button class="chip" data-preset="outposts">Outposts</button>
              <button class="chip" data-preset="crux" title="Crux of Nothingness. Ready ones can be revealed with An Audience with the King.">Crux</button>
              <button class="chip" data-preset="citadels">&#9733; Citadels</button>
              <button class="chip" data-preset="deadly">&#9760; Deadly Boss</button>
              <button class="chip" data-preset="bosses">Bosses</button>
              <button class="chip" data-preset="towers">Towers</button>
              <button class="chip" data-preset="uniques">Uniques</button>
            </div>

            <div class="controls" style="margin-bottom:10px">
              <label>Off-screen arrows
                <select id="atlasArrowMode" class="numin" style="width:auto;text-align:left" disabled>
                  <option value="custom">Custom</option>
                  <option value="highlights">Follow highlights</option>
                  <option value="off">Off</option>
                </select>
              </label>
              <button class="chip" id="atlasArrowClear" hidden>Clear arrows</button>
              <span class="hint-row" id="atlasArrowHint"></span>
            </div>

            <!-- active rules (removable chips) -->
            <div id="atlasActive" style="margin:0 0 8px"></div>

            <!-- group filter + search -->
            <div class="controls" style="gap:6px;margin:0 0 8px;flex-wrap:wrap">
              <button class="chip on" data-group="all">All</button>
              <button class="chip" data-group="Cities" data-search="all cities citys city biome faridun city ezomyte city vaal city 4 tablets 4 tablet slots">Cities</button>
              <button class="chip" data-group="Kind">Kind</button>
              <button class="chip" data-group="Type">Type</button>
              <button class="chip" data-group="Content">Content</button>
              <button class="chip" data-group="Map">Map</button>
              <span style="flex:1"></span>
              <button class="chip" id="atlasHlSelOnly">Active only</button>
              <button class="chip" id="atlasHlClear">Clear all</button>
              <input type="search" id="atlasHlFilter" placeholder="search&hellip;" style="width:160px">
            </div>

            <div class="hint-row" id="cityHint" style="margin:8px 0" hidden>Unfinished / total maps, excluding Citadels. For a fourth Tablet, choose the extra slot in History of the Precursors.</div>
            <div id="atlasHlTable" style="max-height:460px;overflow:auto;border:1px solid var(--line);border-radius:6px">
              <span class="hint-row" style="padding:8px;display:block">Open the Atlas in-game + Refresh to list filters.</span>
            </div>
          </div>

          <div class="group" data-part="Display">
            <h3>Map visibility &amp; route markers</h3>
            <div class="controls" id="atlasOpts" style="gap:14px;margin:0 0 8px;flex-wrap:wrap;font-size:12px">
              <label title="Hide maps you've already completed (declutter)"><input type="checkbox" data-atset="atlasHideCompleted"> Hide completed</label>
              <label title="Hide maps you can run right now"><input type="checkbox" data-atset="atlasHideAccessible"> Hide accessible</label>
              <label title="Draw in-game content art above tracked + fogged maps"><input type="checkbox" data-atset="atlasShowContentIcons"> Content icons</label>
              <label title="Content icon size (px)">Icon size <input type="number" data-atset="atlasContentIconSize" min="12" max="64" step="1" style="width:56px"></label>
              <label title="Spacing of the directional arrows along routes">Route arrow spacing <input type="number" data-atset="atlasRouteArrowSpacing" min="1.5" max="18" step="0.5" style="width:56px"></label>
            </div>
          </div>
          <div class="group" data-part="Colour groups">
            <h3 class="top">Map colour groups
              <span class="hint-row" style="font-weight:400">recolour a whole category at once (Citadels, Halls, Uniques&hellip;)</span>
              <span style="flex:1"></span>
              <button class="chip" id="atlasGroupAdd">+ Add group</button>
            </h3>
            <div id="atlasGroups"></div>
          </div>
      </section>

      <section class="view" data-view="settings" hidden>
          <div class="group" data-part="General">
            <h3>Map overlay</h3>
            <div class="row"><div class="rl">Show terrain<small>Shade walkable ground and trace walls.</small></div>
              <label class="sw"><input type="checkbox" data-set="showTerrain"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show player blip<small>Mark your position with a blue dot.</small></div>
              <label class="sw"><input type="checkbox" data-set="showPlayerBlip"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show other players<small>Label other players on the large map with name, level and class.</small></div>
              <label class="sw"><input type="checkbox" data-set="showOtherPlayers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide junk entities<small>Skip cosmetic effects and daemon markers.</small></div>
              <label class="sw"><input type="checkbox" data-set="hideJunk"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Navigation paths<small>Draw routes to selected landmarks.</small></div>
              <label class="sw"><input type="checkbox" data-set="showPath"><span class="track"></span><span class="knob"></span></label></div>
          </div>
          <div class="group" data-part="General">
            <h3>Window &amp; performance</h3>
            <div class="row"><div class="rl">Open this window at start<small>Use a separate monitor when available. <span data-hk-label="settingsWindow">F12</span> shows or hides this window. Closing it quits the overlay.</small></div>
              <label class="sw"><input type="checkbox" data-set="guiOpenAtStart"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Always show overlay<small>Keep drawing when another window has focus.</small></div>
              <label class="sw"><input type="checkbox" data-set="alwaysShowOverlay"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide overlay on stream<small>Screen recordings and streams do not show the overlay or this window. Windows 10 2004 or newer.</small></div>
              <label class="sw"><input type="checkbox" data-set="hideFromCapture"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Overlay FPS cap<small>Use 0 for automatic (up to 60 FPS) or set a limit from 15 to 360.</small></div>
              <input class="numin" type="number" step="1" min="0" max="360" data-set="fpsCap"></div>
            <div class="row"><div class="rl">Add path target<small>Adds the nearest navigation target outside the Atlas.</small></div>
              <select class="numin" style="width:100px" data-hk="addTarget"></select></div>
            <div class="row"><div class="rl">Clear path targets</div>
              <select class="numin" style="width:100px" data-hk="clearTargets"></select></div>
            <div class="row"><div class="rl">Atlas route tile<small>Inspect the hovered tile and set route START / END.</small></div>
              <select class="numin" style="width:100px" data-hk="atlasPick"></select></div>
            <div class="row"><div class="rl">Quit overlay<small>None uses the tray menu instead.</small></div>
              <select class="numin" style="width:100px" data-hk="quit"></select></div>
            <div class="row"><div class="rl">Settings window<small>None uses the tray menu instead.</small></div>
              <select class="numin" style="width:100px" data-hk="settingsWindow"></select></div>
            <div class="row"><div class="rl">Hide or show the overlay<small>Press again to bring it back. It is always visible after a restart.</small></div>
              <select class="numin" style="width:100px" data-hk="toggleDrawing"></select></div>
            <div class="row"><div class="rl">Hide or show prices<small>Ground, hover, stash, Runeforge and Ritual prices.</small></div>
              <select class="numin" style="width:100px" data-hk="togglePrices"></select></div>
          </div>
          <div class="group" data-part="Navigation" id="routePanel">
            <h3 class="top">Route targets <span class="tag" id="routeCount"></span></h3>
            <div class="controls">
              <input id="routeSearch" type="search" placeholder="Find a target in this area" aria-label="Find a route target">
              <button id="routeClear" disabled>Clear routes</button>
            </div>
            <div id="routeList"></div>
            <p class="hint-row"><span data-hk-label="addTarget">F6</span> adds the nearest target. <span data-hk-label="clearTargets">F7</span> clears routes. Set automatic routes under Campaign or Ritual.</p>
          </div>
          <div class="group" data-part="Navigation">
            <h3>Routes &amp; objectives</h3>
            <div class="row"><div class="rl">Partial navigation routes<small>Stop at the closest reachable point if a full path is unavailable</small></div>
              <label class="sw"><input type="checkbox" data-set="allowPartialRoutes"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Clean objective markers<small>Prefer precise live targets, suppress duplicates and retire completed objectives</small></div>
              <label class="sw"><input type="checkbox" data-set="cleanObjectiveMarkers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Curated landmark names<small>Community labels (boss / reward / exits)</small></div>
              <label class="sw"><input type="checkbox" data-set="useCuratedLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Community landmarks<small>Additional area-scoped tile and live entity targets</small></div>
              <label class="sw"><input type="checkbox" data-set="showCommunityLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Auto-select community targets<small>On first area entry when category Auto-Radar is off</small></div>
              <label class="sw"><input type="checkbox" data-set="autoRouteCommunityLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Room landmarks<small>Discover campaign objectives from AreaGraph rooms (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="showRoomLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Distant entities<small>Read the sleeping entity map for far monsters, chests and Abyss markers (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="showDistantEntities"><span class="track"></span><span class="knob"></span></label></div>
          </div>

          <div class="group" data-part="Health bars">
            <h3>Monster health bars</h3>
            <p class="hint-row">Select the rarities that should show a health bar. Clear all four to hide bars.</p>
            <div class="hpgrid">
              <span class="hph">On</span><span class="hph">Rarity</span><span class="hph">Width</span><span class="hph">Border</span><span class="hph">Thick</span>
              <input type="checkbox" data-set="hpBarNormal">
              <span class="hpr">Normal</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthNormal">
              <input type="color" class="i-color" data-hpcolor="borderColorNormal">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderNormal">
              <input type="checkbox" data-set="hpBarMagic">
              <span class="hpr" style="color:var(--magic)">Magic</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthMagic">
              <input type="color" class="i-color" data-hpcolor="borderColorMagic">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderMagic">
              <input type="checkbox" data-set="hpBarRare">
              <span class="hpr" style="color:var(--rare)">Rare</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthRare">
              <input type="color" class="i-color" data-hpcolor="borderColorRare">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderRare">
              <input type="checkbox" data-set="hpBarUnique">
              <span class="hpr" style="color:var(--unique)">Unique</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthUnique">
              <input type="color" class="i-color" data-hpcolor="borderColorUnique">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderUnique">
            </div>
            <div class="hpshared">
              <label>Height<input class="numin" type="number" step="1" min="1" max="30" data-hp="height"></label>
              <label>Offset X<input class="numin" type="number" step="1" data-hp="offsetX"></label>
              <label>Offset Y<input class="numin" type="number" step="1" data-hp="offsetY"></label>
            </div>
            <p class="hint-row">Bar fill follows the monster icon color; set border color &amp; thickness per rarity (thickness 0 = no border). Offset Y negative = above the mob.</p>
          </div>
          <div class="group" data-part="Monster ground rings">
            <h3>Monster ground rings</h3>
            <p class="hint-row">Draw a flat ring on the ground around living hostile monsters. Clear all four to hide rings.</p>
            <div class="row"><div class="rl">Normal</div>
              <label class="sw"><input type="checkbox" data-set="monsterRingNormal"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl" style="color:var(--magic)">Magic</div>
              <label class="sw"><input type="checkbox" data-set="monsterRingMagic"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl" style="color:var(--rare)">Rare</div>
              <label class="sw"><input type="checkbox" data-set="monsterRingRare"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl" style="color:var(--unique)">Unique</div>
              <label class="sw"><input type="checkbox" data-set="monsterRingUnique"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Ring radius<small>World units (20&ndash;200)</small></div>
              <input class="numin" type="number" step="1" min="20" max="200" data-set="monsterRingRadius"></div>
          </div>
          <div class="group" data-part="Terrain">
            <h3>Terrain <span class="tag"> · walkable overlay</span></h3>
            <div class="row"><div class="rl">Interior fill<small>Wash over walkable cells</small></div>
              <span class="trow-ctl">
                <input type="color" class="i-color" data-tcolor="interiorColor">
                <input type="range" class="op" min="0" max="100" data-topacity="interiorOpacity">
                <span class="opv" data-topv="interiorOpacity">—</span></span></div>
            <div class="row"><div class="rl" style="color:var(--poi)">Wall edge<small>Outlines around rooms</small></div>
              <span class="trow-ctl">
                <input type="color" class="i-color" data-tcolor="edgeColor">
                <input type="range" class="op" min="0" max="100" data-topacity="edgeOpacity">
                <span class="opv" data-topv="edgeOpacity">—</span></span></div>
            <p class="hint-row">Edits rebuild the terrain bitmap; use &ldquo;Show terrain&rdquo; above to hide it entirely.</p>
          </div>
          <div class="group" data-part="Calibration">
            <h3>Map calibration</h3>
            <div class="row"><div class="rl">Scale multiplier<small>Projection scale of the map overlay</small></div>
              <input class="numin" type="number" step="0.01" data-set="scaleMul"></div>
            <div class="row"><div class="rl">Offset X</div><input class="numin" type="number" step="1" data-set="offX"></div>
            <div class="row"><div class="rl">Offset Y</div><input class="numin" type="number" step="1" data-set="offY"></div>
            <p class="hint-row">Adjust here &mdash; changes apply live (no in-game hotkeys).</p>
          </div>
      </section>

      <section class="view" data-view="guidance" hidden>
          <div class="group" data-part="Prompts">
            <h3>Guided Play</h3>
            <div class="row"><div class="rl">Show prompts<small>Show brief prompts near the top of the game screen. They never click or move for you.</small></div>
              <label class="sw"><input type="checkbox" data-gd="enabled" aria-label="Guided Play enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Ritual complete<small>Show the next destination when a route is ready. Completion alerts also work with Ritual Grind off.</small></div>
              <label class="sw"><input type="checkbox" data-gd="ritualCompletion" aria-label="Ritual completion prompt"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Altar nearby<small>Alert once as you approach an unfinished altar on your selected route.</small></div>
              <label class="sw"><input type="checkbox" data-gd="ritualApproach" aria-label="Ritual altar nearby cue"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Boss defeated<small>Alert once a unique enemy you fought stays dead.</small></div>
              <label class="sw"><input type="checkbox" data-gd="bossDefeated" aria-label="Boss defeated prompt"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Map done<small>Alert once the map boss and all known Ritual altars are done. Needs the boss room, which Ritual Grind and Auto-Radar find.</small></div>
              <label class="sw"><input type="checkbox" data-gd="mapDone" aria-label="Map done prompt"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Ritual range<small>Draw the range around Ritual wisps: green inside, orange outside. Warn once when you leave it.</small></div>
              <label class="sw"><input type="checkbox" data-gd="ritualRange" aria-label="Ritual range circle and warning"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Ritual range radius (m)</div>
              <input class="numin" type="number" step="0.5" min="1" max="10" data-gd="ritualRangeMetres" aria-label="Ritual range radius"></div>
            <div class="row"><div class="rl">Blue spirit<small>Alert when a spirit in the Crux of Nothingness maze starts leading you to the boss portal. Marks the spirits and the portal on screen, with an arrow to the next one.</small></div>
              <label class="sw"><input type="checkbox" data-gd="spiritGuide" aria-label="Blue spirit prompt"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Valuable drops<small>Alert once per ground drop in a map.</small></div>
              <label class="sw"><input type="checkbox" data-gd="valuableDrops" aria-label="Valuable drop prompt"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Minimum drop value (ex)</div>
              <input class="numin" type="number" step="1" min="0" data-gd="lootMinEx" aria-label="Minimum drop value"></div>
          </div>
          <div class="group" data-part="Prompts">
            <h3>Voice</h3>
            <div class="row"><div class="rl">Speak prompts<small>Speak every prompt with the Windows voice, so you do not have to watch the screen.</small></div>
              <label class="sw"><input type="checkbox" data-gd="voice" aria-label="Speak prompts"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Voice volume (0-100)</div>
              <input class="numin" type="number" step="5" min="0" max="100" data-gd="voiceVolume" aria-label="Voice volume"></div>
            <p class="hint-row">Example &nbsp; <b>Ritual complete &middot; Follow the route to the next altar</b></p>
          </div>
          <div class="group" data-part="Character">
            <h3>Character <span class="tag"> · opt-in &middot; experimental &middot; display only</span></h3>
            <div class="row"><div class="rl">Character helpers<small>Warnings and timers for your own character. They never use a flask or press a key.</small></div>
              <label class="sw"><input type="checkbox" data-ch="enabled" aria-label="Character helpers enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Low life warning<small>Shows a red alert and speaks once when life drops. Uses energy shield when that is your real pool. Silent in town.</small></div>
              <label class="sw"><input type="checkbox" data-ch="lowLife" aria-label="Low life warning"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Warn below (%)</div>
              <input class="numin" type="number" step="5" min="5" max="90" data-ch="lowLifePercent" aria-label="Low life percent"></div>
            <div class="row"><div class="rl">Buff bar<small>Shows time left and stacks for your watched buffs.</small></div>
              <label class="sw"><input type="checkbox" data-ch="buffBar" aria-label="Buff bar"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Announce expired buffs<small>Speaks when a watched timed buff runs out in a map.</small></div>
              <label class="sw"><input type="checkbox" data-ch="buffExpiry" aria-label="Announce expired buffs"><span class="track"></span><span class="knob"></span></label></div>
            <p class="hint-row">Speech uses the Voice switch and volume from Guided Play.</p>
            <div class="row"><div class="rl">Watched buffs<small>Click to remove. Up to 20.</small></div></div>
            <div class="chips" id="chWatch"></div>
            <div class="row"><div class="rl">Active buffs<small>Click to watch.</small></div></div>
            <div class="chips" id="chActive"></div>
            <div class="hint-row" id="chStatus"></div>
          </div>
      </section>

      <section class="view" data-view="value" hidden>
          <!-- Shared pricing config: applies to BOTH the ground overlay and the hover chip. -->
          <div class="group" data-part="Pricing">
            <h3>Price source <span class="tag"> · poe.ninja</span></h3>
            <p class="hint-row">Ground loot, hover, monolith and Ritual prices share a league. Prices refresh in the background every two hours.</p>
            <div class="row"><div class="rl">Price league<small>Leave blank to auto-detect your league (HC/SC/Standard) from the game</small></div>
              <input class="numin" type="text" id="giLeague" data-gi="league" placeholder="auto-detect" style="width:200px"></div>
            <div class="row"><div class="rl">Low-listing warning<small>Flag a price backed by fewer than N live listings with a &ldquo;?&rdquo; (possible mislisting). 0 = never flag</small></div>
              <input class="numin" type="number" step="1" min="0" data-gi="minQuantity"></div>
            <p class="hint-row">Pricing status · <span id="priceStatus" style="color:var(--ink-dim)">&mdash;</span></p>
          </div>

          <!-- Ground loot value labels. -->
          <div class="group" data-part="Ground loot">
            <h3>Ground loot</h3>
            <div class="row"><div class="rl">Show ground loot value<small>Draw a value label over dropped items on the map</small></div>
              <label class="sw"><input type="checkbox" data-gi="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <p class="hint-row">Priced categories</p>
            <div class="chips" id="giCats">
              <button class="chip" data-gicat="Uniques">Uniques</button>
              <button class="chip" data-gicat="Currency">Currency</button>
              <button class="chip" data-gicat="Forgemarks">Forgemarks</button>
              <button class="chip" data-gicat="Runes">Runes</button>
              <button class="chip" data-gicat="SoulCores">Soul Cores</button>
              <button class="chip" data-gicat="UncutGems">Uncut Gems</button>
              <button class="chip" data-gicat="Essences">Essences</button>
              <button class="chip" data-gicat="Fragments">Fragments</button>
              <button class="chip" data-gicat="Tablets">Tablets</button>
              <button class="chip" data-gicat="Delirium">Delirium</button>
              <button class="chip" data-gicat="Idols">Idols</button>
              <button class="chip" data-gicat="Abyss">Abyss</button>
              <button class="chip" data-gicat="Ritual">Ritual</button>
              <button class="chip" data-gicat="Breach">Breach</button>
              <button class="chip" data-gicat="Expedition">Expedition</button>
            </div>
            <p class="hint-row">Minimum values in Exalted Orbs</p>
            <div class="row"><div class="rl">Unique items</div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="uniqueMinEx"></div>
            <div class="row"><div class="rl">Currency</div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="currencyMinEx"></div>
            <div class="row"><div class="rl">Other drops<small>Includes runes, essences and fragments.</small></div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="otherMinEx"></div>
            <div class="row"><div class="rl">Highlight threshold (Ex)</div>
              <input class="numin" type="number" step="1" min="0" data-gi="highlightMinEx"></div>
            <div class="row"><div class="rl">Gold at 1 Divine<small>Use the current Divine rate and override tier colours at or above it. The Ex threshold applies if the rate is unavailable.</small></div>
              <label class="sw"><input type="checkbox" data-gi="highlightAtDivine"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Currency-relative price colours<small>Gray, green, yellow, cyan and magenta using Chaos and Divine exchange rates</small></div>
              <label class="sw"><input type="checkbox" data-gi="useCurrencyPriceTiers"><span class="track"></span><span class="knob"></span></label></div>
            <p class="hint-row">Unidentified uniques show their name and price. All other drops show the price only.</p>
          </div>

          <div class="group" data-part="On hover">
            <h3>Item tooltips</h3>
            <div class="row"><div class="rl">Show item value on hover<small>A price chip beside the game tooltip in inventory / stash / vendor / reward UIs</small></div>
              <label class="sw"><input type="checkbox" data-hv="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Price unique rolls<small>Search the official trade site for similar listings when a unique you hover, or see in the Ritual shop, has rolls in the top 20% of their range; sends the item name and rolls to pathofexile.com, through a site API that GGG does not document for third-party tools</small></div>
              <label class="sw"><input type="checkbox" data-hv="rollPrices"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Skip cheap uniques (ex)<small>No search when the poe.ninja average is below this, unless at least two rolls are high and all rolls together reach 90%; 0 = search all</small></div>
              <input class="numin" type="number" step="1" min="0" data-hv="rollMinAverageEx"></div>
            <div class="row"><div class="rl">Gear inspection<small>Show item level, sockets and rolled explicit mods on hover (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-hv="showItemInspection"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Highlight threshold<small>Emphasize the chip at or above this (stack) value (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-hv="highlightMinEx"></div>
            <p class="hint-row">Hovering is explicit intent, so this ignores the ground category toggles &amp; value floors &mdash; any priced item shows. Stacks show the per-unit price and the stack total.</p>
          </div>
          <div class="group" data-part="On hover">
            <h3>Rare gear build fit</h3>
            <div class="row"><div class="rl">Show build fit on hover<small>Estimate how well rolled affixes suit bundled community build profiles</small></div>
              <label class="sw"><input type="checkbox" data-rare="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Candidate score</div><input class="numin" type="number" min="1" max="30" step="0.5" data-rare="minScore"></div>
            <div class="row"><div class="rl">Flag high-level unidentified bases</div><label class="sw"><input type="checkbox" data-rare="unidTopBases"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Minimum item level</div><input class="numin" type="number" min="1" max="100" step="1" data-rare="unidMinItemLevel"></div>
          </div>
          <div class="group" data-part="Waystones &amp; tablets" id="waystoneCard">
            <h3>Waystone &amp; Precursor Tablet Analyzer <span class="tag"> · experimental</span></h3>
            <div class="row"><div class="rl">Analyze items<small>Show the hovered item here and beside its price. Identification uses the displayed base name and still needs live validation.</small></div>
              <label class="sw"><input type="checkbox" data-wa="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Highlight stash matches</div><label class="sw"><input type="checkbox" data-wa="highlightStash"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Highlight vendor matches</div><label class="sw"><input type="checkbox" data-wa="highlightNpc"><span class="track"></span><span class="knob"></span></label></div>
            <div id="waHover" class="znotes" style="display:block;margin:10px 0 4px"></div>
            <div class="row"><div class="rl"><b>Visible stash / vendor matches</b><small>Matches appear when a stash or vendor panel is open.</small></div><span class="hint-row" id="waMatchInfo">&mdash;</span></div>
            <div id="waMatches"></div>
            <details id="waRatings" style="margin:12px 0">
              <summary style="cursor:pointer">Mod ratings and colours</summary>
              <p class="hint-row">Defaults depend on the roll. An override applies to every line of that mod. The list includes historical IDs.</p>
              <div id="waPalette" class="modedit"></div>
              <input id="waSearch" type="search" class="matchin" placeholder="Search mod ID or stat" aria-label="Search mod ID or stat">
              <div id="waResults"></div>
              <div class="modedit"><button class="chip" id="waPrev">Previous</button><span class="hint-row" id="waCount"></span><button class="chip" id="waNext">Next</button></div>
              <textarea id="waJson" class="matchin" rows="3" aria-label="Mod ratings JSON" placeholder="Paste ratings JSON here or export to copy"></textarea>
              <div class="modedit"><button class="chip" id="waExport">Export</button><button class="chip" id="waImport">Import</button><button class="chip" id="waReset">Reset ratings</button></div>
              <p role="status" id="waStatus" class="hint-row"></p>
            </details>
            <div class="row"><div class="rl"><b>Profiles</b><small>Kind Any/Waystone/Tablet &middot; min tier for Waystones &middot; type and min uses for Tablets &middot; mod groups: comma = OR, + = AND, avoided = NOT. Unknown fields and unreadable or incomplete mods fail closed.</small></div></div>
            <div id="waProfiles"></div>
            <button type="button" class="addbtn" id="waAddProfile">+ Add analyzer profile</button>
          </div>

      </section>

      <section class="view" data-view="highlights" hidden>
          <div class="group">
            <h3>Where to highlight</h3>
            <div class="row"><div class="rl">Enable item highlights<small>Show matching item borders in vendor, stash and player shop grids</small></div>
              <label class="sw"><input type="checkbox" data-ih="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Vendor</div><label class="sw"><input type="checkbox" data-ih="highlightNpc"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Stash</div><label class="sw"><input type="checkbox" data-ih="highlightStash"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Player shops<small>The merchant tabs of other players. Closed tabs with matches get a border and the number of matches. Rules can set a highest price.</small></div><label class="sw"><input type="checkbox" data-ih="highlightMerchant"><span class="track"></span><span class="knob"></span></label></div>
          </div>
          <div class="group">
            <h3>Rules</h3>
            <p class="hint-row">The first matching rule marks the item.</p>
            <button type="button" class="chip" id="ihBelts" title="Marks normal belts for up to 1 exalted in player shops. Change the type, rarity or price in the rule.">+ Belt buyer</button>
            <div id="ihRules"></div>
            <button type="button" class="chip" id="ihAdd">+ Add highlight rule</button>
          </div>
      </section>

      <section class="view" data-view="console" hidden>
        <div class="logTools">
          <h3 style="flex:1;margin:0">Session output</h3>
          <button class="chip" id="logCopy">Copy</button>
          <button class="chip" id="logClear">Clear</button>
          <span class="hint-row" id="logStatus" role="status"></span>
        </div>
        <div id="logLines" role="log" aria-label="Session output" tabindex="0"></div>
      </section>
    </main>
  <div class="notice" role="status"></div>
</div>

<script>
const $ = s => document.querySelector(s);
const $$ = s => [...document.querySelectorAll(s)];
let state=null, zone=null, grind=null, grindCfg={};
let activeTab='settings';
let atlasData=null, atlasHl=null, atlasNav=null, atlasArrow=null, atlasHlSelOnly=false, atlasGroup='all';

// Match names and metadata without splitting or reordering the saved rule list.
const mechanics={
  campaign:['Quest','Waypoint','Checkpoint','Transition','Campaign'], abyss:['Abyss'], battlefield:['Battlefield','Conqueror','Supplies','WarSpoils','WarProvisions'],
  breach:['Breach'], delirium:['Delirium','Affliction'], essence:['Essence'],
  expedition:['Expedition','Logbook','Remnant','Runeforge'], incursion:['Incursion','WaygateDevice','Vaal Ruins'],
  monolith:['Monolith'], ritual:['Ritual'], shrine:['Metadata/Shrines/','Shrine'], strongbox:['StrongBoxes','Strongbox']
};
// [id, title, icon path, selector of the page's master on/off setting]. One item = group heading.
const pages=[
  ['Overlay'],
  ['settings','Radar settings','M12 2l9 5v10l-9 5-9-5V7zM16 12a4 4 0 1 1-8 0 4 4 0 1 1 8 0'],
  ['filters','Display rules','M4 6h6m4 0h6M4 12h2m4 0h10M4 18h10m4 0h2M10 4v4M6 10v4m8 2v4'],
  ['campaign','Campaign','M4 20l5-8-3-5 5-4 8 3-5 5 5 7M3 20h3m11-2h4','[data-ar="enabled"]'],
  ['guidance','Guidance','M9 18h6m-5 3h4M12 2a7 7 0 0 0-4 12c1 1 1 2 1 4h6c0-2 0-3 1-4a7 7 0 0 0-4-12z','[data-gd="enabled"]'],
  ['landmarks','Landmarks','M5 21V4l7-1 7 3v10l-7-3-7 1'],
  ['atlas','Atlas','M2 5l7-3 6 3 7-3v17l-7 3-6-3-7 3zM9 2v17m6-14v17'],
  ['console','Console','M2 4h20v16H2zM6 8l4 4-4 4m6 0h6'],
  ['Economy'],
  ['value','Item Value','M3 9l5-6h8l5 6-9 12zM3 9h18M8 9l4 12 4-12-4-6z'],
  ['highlights','Item Highlights','M3 3h6M3 3v6M21 3h-6m6 0v6M3 21h6m-6 0v-6m18 6h-6m6 0v-6M9 9h6v6H9z','[data-ih="enabled"]'],
  ['stash','Stash & inventory','M3 4h18v16H3zM3 12h18M10 8h4m-4 8h4','[data-sv="enabled"]'],
  ['exchange','Currency Exchange','M3 7h17l-4-4M21 17H4l4 4','[data-ce="enabled"]'],
  ['Mechanics'],
  ['abyss','Abyss','M3 4l9 4 9-4-9 17zM3 4l9 10 9-10'],
  ['battlefield','Battlefield','M3 3l4 1 13 16m-5-1 5-5M21 3l-4 1-4 5m-4 5-5 6m0-6 5 5','[data-set="battlefieldAdvisorEnabled"]'],
  ['breach','Breach','M8 3l-5 9 5 9m8-18 5 9-5 9M12 6l-2 6 2 6 2-6z'],
  ['delirium','Delirium','M2 12Q12-3 22 12 12 27 2 12M15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0'],
  ['essence','Essence','M9 3h6m-5 0v7L4 19q-1 2 2 2h12q3 0 2-2l-6-9V3M7 15h10'],
  ['expedition','Expedition','M3 21 16 8m-8-5q10 1 13 13L8 3z','[data-exp="enabled"]'],
  ['incursion','Incursion','M3 21h18M5 21V9l7-6 7 6v12M9 21V11l3-3 3 3v10'],
  ['monolith','Monoliths','M6 21 8 6l4-4 4 4 2 15zM12 2v19','[data-mono="enabled"]'],
  ['ritual','Ritual','M12 2l3 7 7 3-7 3-3 7-3-7-7-3 7-3z','[data-ra="enabled"]'],
  ['shrine','Shrines','M4 21h16M8 17h8m-6 0-3-6h10l-3 6m-2-9V2M5 4l2 3m12-3-2 3'],
  ['strongbox','Strongboxes','M3 10V7q0-3 3-3h12q3 0 3 3v13H3zM3 10h18m-11 0v4h4v-4']
];
let lootChip;
function syncLoot(){
  $('#lootToggle').checked=!!lootChip?.classList.contains('on');
}
function initNavigation(){
  const mobile=$('#mobileNav');
  let group;
  for(const [id,title,path,master] of pages){
    if(!title){
      group=document.createElement('optgroup');
      group.label=id;
      mobile.append(group);
    }else group.append(new Option(title,id));
    const el=document.createElement(title?'button':'h2');
    let item=el;
    if(title){
      item=document.createElement('div');
      item.className='navitem';
      item.append(el);
      el.className='tab';
      el.dataset.tab=id;
      el.innerHTML='<svg aria-hidden="true" viewBox="0 0 24 24"><path d="'+path+'"/></svg>';
      el.onclick=()=>selectPage(id,title);
    }
    el.append(title||id);
    if(master){
      item.insertAdjacentHTML('beforeend','<label class="sw"><input type="checkbox" disabled><span class="track"></span><span class="knob"></span></label>');
      const box=item.querySelector('input');
      box.dataset.master=master;
      box.setAttribute('aria-label',title+' on or off');
      box.parentElement.title='Turn '+title+' on or off';
      // Drive the page's own switch, so every setting keeps a single save path.
      box.onchange=()=>{ const source=$(master); source.checked=box.checked; source.dispatchEvent(new Event('change',{bubbles:true})); };
    }
    $('#navList').append(item);
  }
  $('#navList').insertAdjacentHTML('beforeend','<div class="navnone" hidden>No matching setting</div>');
  document.addEventListener('change',syncMasters);
  initNavSearch();
  mobile.onchange=()=>$('[data-tab="'+mobile.value+'"]').click();
  const session=$('#session');
  $('#stats').onclick=()=>{
    session.showModal();
    pollGrind();
    $('#stats').setAttribute('aria-expanded','true');
  };
  $('#closeSession').onclick=()=>session.close();
  session.onclose=()=>$('#stats').setAttribute('aria-expanded','false');
  session.onclick=e=>{ if(e.clientX<session.getBoundingClientRect().left) session.close(); };
  for(const input of $$('.row input,.row select')){
    const name=input.closest('.row').querySelector('.rl')?.firstChild?.textContent;
    if(name&&!input.hasAttribute('aria-label')) input.setAttribute('aria-label',name+(input.type==='color'?' color':input.type==='range'?' opacity':''));
  }
  for(const input of $$('.hpgrid input')){
    const key=Object.values(input.dataset)[0];
    input.setAttribute('aria-label',key.replace(/([A-Z])/g,' $1'));
  }
  $('#lootToggle').onchange=()=>lootChip?.click();
  selectPage('settings','Radar settings');
}
let settingsLoaded=false;
function syncMasters(){
  $$('[data-master]').forEach(box=>{
    box.checked=$(box.dataset.master).checked;
    box.disabled=!(box.dataset.master.startsWith('[data-exp=')?expSettings:settingsLoaded);
  });
}
/* Headings and setting rows of a page, for the search box. */
function pageRows(id){
  const inFilters=mechanics[id]||id==='exchange'||id==='stash';
  return $$(inFilters?'[data-page="'+id+'"]':'[data-view="'+id+'"]')
    .flatMap(el=>[...(el.matches('.row')?[el]:[]),...el.querySelectorAll('h3,.row,[data-search],#atlasOpts label,.hpshared label,#giCats button')])
    .filter(el=>id!=='filters'||!el.closest('[data-page]'));
}
const rowMatches=(el,q)=>el.dataset.search?.includes(q)||((el.matches('.row')?el.querySelector('.rl'):el)?.textContent||'').toLowerCase().includes(q);
function initNavSearch(){
  const search=$('#navSearch');
  const shown=()=>$$('.tab').filter(t=>!t.parentElement.hidden);
  search.oninput=()=>{
    const q=search.value.trim().toLowerCase();
    let heading, any=false;
    for(const el of $('#navList').children){
      if(el.matches('h2')){ heading=el; el.hidden=true; continue; }
      const tab=el.querySelector('.tab');
      if(!tab) continue;
      el.hidden=!(tab.textContent.toLowerCase().includes(q)||pageRows(tab.dataset.tab).some(r=>rowMatches(r,q)));
      if(!el.hidden){ heading.hidden=false; any=true; }
    }
    $('.navnone').hidden=any;
  };
  search.onkeydown=e=>{
    if(e.key==='Enter'){ e.preventDefault(); shown()[0]?.click(); }
    else if(e.key==='ArrowDown'){ e.preventDefault(); shown()[0]?.focus(); }
    else if(e.key==='Escape'){ search.value=''; search.oninput(); if($('#mobileNav').offsetParent) search.blur(); }
  };
  $('#navList').onkeydown=e=>{
    if(e.key==='Escape'){ search.focus(); search.select(); return; }
    if(e.key!=='ArrowDown'&&e.key!=='ArrowUp') return;
    const tabs=shown(), i=tabs.indexOf(e.target.closest('.navitem')?.querySelector('.tab'));
    if(i<0) return;
    e.preventDefault();
    (tabs[i+(e.key==='ArrowDown'?1:-1)]||(e.key==='ArrowUp'?search:tabs[i])).focus();
  };
  document.addEventListener('keydown',e=>{
    if(e.ctrlKey&&e.key.toLowerCase()==='f'&&search.offsetParent&&!$('dialog[open]')){ e.preventDefault(); search.focus(); search.select(); }
  });
}
/* Jump to the setting that made the search list this page. */
function showSearchHit(id,title){
  $$('.hit').forEach(r=>r.classList.remove('hit'));
  const q=$('#navSearch').value.trim().toLowerCase();
  if(!q||title.toLowerCase().includes(q)) return;
  const hit=pageRows(id).find(r=>rowMatches(r,q));
  const part=hit?.closest('[data-part]')?.dataset.part;
  if(part) $$('.subnav button').find(b=>b.textContent===part)?.click();
  if(hit?.dataset.group==='Cities'){
    $('#atlasHlFilter').value='';
    atlasHlSelOnly=false;
    $('#atlasHlSelOnly').classList.remove('on');
    hit.click();
  }
  hit?.classList.add('hit');
  hit?.scrollIntoView({block:'center'});
}
// Only visible groups participate. Mechanic pages reuse the same rule editor.
function sections(id){
  const view=$('.view:not([hidden])'), bar=$('.subnav');
  bar.replaceChildren();
  const groups=[...view.querySelectorAll('.group')].filter(g=>!g.closest('[hidden]'));
  const name=g=>g.dataset.part||(id==='expedition'?'Overlay':'Overview');
  const parts=id==='expedition'?['Planner','Overlay','Weights','Modifiers','Advanced','Rules']:[...new Set(groups.map(name))];
  if(parts.length<2) return;
  for(const part of parts){
    const button=document.createElement('button');
    button.textContent=part;
    button.onclick=()=>{
      groups.forEach(g=>g.hidden=name(g)!==part);
      for(const b of bar.children) b.setAttribute('aria-pressed',b===button);
      view.scrollTop=0;
      if(part==='Navigation') pollRoutes();
    };
    bar.append(button);
  }
  bar.firstChild.click();
}
function selectPage(id,title){
  if(activeTab==='console') logFollow=atLogEnd();
  activeTab=id;
  $('#mobileNav').value=id;
  const terms=mechanics[id];
  const economyCard=id==='exchange'||id==='stash';
  const view=terms||economyCard?'filters':id;
  $$('.tab').forEach(t=>{
    t.classList.toggle('on',t.dataset.tab===id);
    if(t.dataset.tab===id) t.setAttribute('aria-current','page'); else t.removeAttribute('aria-current');
  });
  $$('[data-part]').forEach(g=>g.hidden=false);
  $$('.view').forEach(v=>v.hidden=v.dataset.view!==view);
  $('.pageTitle').textContent=title;
  _iconPop?.classList.remove('open');
  if(view==='filters'){
    const options=$('#mechanicOptions');
    $$('#mechanicOptions > .row:not(#lootRow)').forEach(row=>row.hidden=row.dataset.page!==id);
    lootChip=$('#giCats [data-gicat="'+(id==='essence'?'Essences':title)+'"]');
    $('#lootRow').hidden=!lootChip;
    syncLoot();
    options.hidden=!options.querySelector('.row:not([hidden])');
    $('#hiddenTitle').closest('.group').hidden=id!=='filters';
    $('#ruleCard').hidden=economyCard;
    $('#ruleSearch').value='';
    $('#drAdd').textContent=terms?'+ Draft rule':'+ Blank rule';
    $('#drPick').hidden=!!terms;
    $('#drAdd').title='Starts disabled. Check the match conditions before enabling.';
    $$('#mechanicCards > *').forEach(el=>el.hidden=el.dataset.page!==id);
    renderDrules();
  }
  $('.view:not([hidden])').scrollTop=0;
  sections(id);
  showSearchHit(id,title);
  const search=$('#navSearch');
  if(search.value){ search.value=''; search.oninput(); }
  if($('#mobileNav').offsetParent) $('#mobileNav').focus();
  else if(document.activeElement===search){ $('.pageTitle').focus({preventScroll:true}); $('.tab.on').scrollIntoView({block:'nearest'}); }
  if(id==='settings'||id==='value'||id==='highlights'||id==='guidance'||economyCard||terms) loadSettings();
  if(id==='value') pollPrices();
  if(id==='value') pollWaystone();
  if(id==='landmarks') loadLandmarks();
  if(id==='atlas'){ pollAtlasSearch(); if(!atlasData) loadAtlas(); else renderAtlas(); }
  if(id==='expedition') pollExpedition(true);
  if(id==='ritual') pollCrux();
  if(id==='console'){
    if(logFollow) logLines.scrollTop=logLines.scrollHeight;
    pollConsole();
  }
}

const logLines=$('#logLines');
let logAfter=0, logBusy=false, logFollow=true;
function atLogEnd(){ return logLines.scrollHeight-logLines.clientHeight-logLines.scrollTop<=2; }
async function pollConsole(){
  if(logBusy || document.hidden || activeTab!=='console') return;
  logBusy=true;
  try{
    const lines=await getJSON('/api/console?after='+logAfter);
    if(!lines.length || document.hidden || activeTab!=='console') return;
    const follow=atLogEnd();
    for(const line of lines){
      const row=document.createElement('div');
      if(line.error) row.className='error';
      row.textContent=(line.error?'[error] ':'')+line.text+'\n';
      logLines.append(row);
      logAfter=line.sequence;
    }
    while(logLines.childElementCount>1000) logLines.firstChild.remove();
    if(follow) logLines.scrollTop=logLines.scrollHeight;
  }catch{ /* Retry on the next dashboard tick. */ }
  finally{ logBusy=false; }
}
$('#logClear').onclick=()=>{
  logLines.replaceChildren();
  $('#logStatus').textContent='';
};
$('#logCopy').onclick=async()=>{
  try{
    await navigator.clipboard.writeText(logLines.textContent);
    $('#logStatus').textContent='Copied';
  }catch{ $('#logStatus').textContent='Copy failed. Select the text and press Ctrl+C.'; }
};

/* ── polling (session vitals, zone and counts) ── */
async function getJSON(u){ const r=await fetch(u,{cache:'no-store'}); if(!r.ok) throw 0; return r.json(); }
function setConn(live){
  $('#conn').classList.toggle('live',live);
  $('#connTxt').textContent=live?(state.inGame?'In game':'Town / menu'):'Offline';
  $('#sessionStatus').textContent=live?'':state?'Disconnected. Showing the last available session.':'Waiting for session data.';
  if(!live){
    $('#areaChip').textContent='';
    $('#ceLive').textContent='Disconnected. Waiting for market data.';
    $('#expStatus').textContent='Offline';
    $('#priceStatus').textContent='Offline';
  }
}

async function tick(){
  if(activeTab==='console') pollConsole();
  if(activeTab==='atlas') pollAtlasSearch();
  if(activeTab==='ritual') pollCrux();
  try{
    state = await getJSON('/state');
    setConn(true);
    try{ zone = await getJSON('/api/zone'); }catch(e){ zone=null; }
    if($('#session').open) pollGrind();
    renderState();
    if(activeTab==='value'){ pollPrices(); pollWaystone(); }   // keep league/status + hovered waystone card live
    if(!settingsLoaded) loadSettings();
    if(activeTab==='expedition'||!expSettings) pollExpedition(false);
    if(activeTab==='settings'&&!$('#routePanel').hidden) pollRoutes();
    syncMasters();
    if(activeTab==='guidance') renderBuffs();
  }catch(e){ setConn(false); routes=null; renderRoutes(); }
}

/* ── settings tab (writes radar/visual via the loopback-gated /api/settings) ── */
async function loadSettings(){
  try{
    const s = await getJSON('/api/settings');
    $$('[data-set]').forEach(el=>{
      const k=el.dataset.set;
      if(el.type==='checkbox') el.checked=!!s[k];
      else if(s[k]!==undefined) el.value=s[k];
    });
    hpBars = s.hpBars || null;
    terrain = s.terrain || null;
    gi = s.groundItems || {};
    hover = s.hoverPrice || {};
    sv = s.stashValue || {};
    hotkeys = s.hotkeys || null;
    if(hotkeys){
      $$('[data-hk]').forEach(el=>{ if(hotkeys[el.dataset.hk]!==undefined) el.value=hotkeys[el.dataset.hk]; });
      updateHotkeyLabels();
    }
    mono = s.monoliths || {};
    ce = s.currencyExchange || {};
    ra = s.ritualAdvisor || {};
    ih = s.itemHighlight || null;
    wa = s.waystoneAnalyzer || {enabled:false,highlightNpc:true,highlightStash:true,profiles:[]};
    rare = s.rareScoring || null;
    grindCfg = s.grind || {};
    if(activeTab==='value') loadModVocab().then(()=>renderWaystone());
    renderAutoRadar(s.autoRadar);
    renderGuidance(s.guidance);
    renderCharacter(s.character);
    renderGrindCfg();
    renderHpBars(); renderTerrain(); renderGround(); renderHover(); renderStashValue(); renderMono(); renderExchange(); renderRitualAdvisor(); renderItemHighlights(); renderRareScoring(); renderWaystone();
    settingsLoaded=true; syncMasters();
  }catch(e){}
}

// Only fetch the current area’s targets while its editor is visible.
let routes=null, routeBusy=false;
async function pollRoutes(){
  if(routeBusy) return;
  routeBusy=true;
  try{
    const next=await getJSON('/api/nav');
    if(JSON.stringify(next)!==JSON.stringify(routes)){
      routes=next;
      renderRoutes();
    }
  }catch{ routes=null; renderRoutes(); }
  finally{ routeBusy=false; }
}
function renderRoutes(){
  const list=$('#routeList'), q=$('#routeSearch').value.toLowerCase().trim();
  const order=routes?.order||[];
  const active=new Set((routes?.selected||[]).map(t=>t.id));
  const targets=(routes?.targets||[]).filter(t=>t.name.toLowerCase().includes(q));
  const focused=document.activeElement.dataset.target;
  $('#routeClear').disabled=!active.size;
  $('#routeCount').textContent=routes?active.size+' selected':'';
  const scroll=list.scrollTop;
  list.replaceChildren();
  if(!targets.length){
    list.textContent=!routes?'Route targets unavailable.':q?'No matching targets.':'No targets found in this area.';
    return;
  }
  for(const t of targets){
    const slot=order.indexOf(t.id);
    const button=document.createElement('button');
    button.dataset.target=t.id;
    button.setAttribute('aria-pressed',active.has(t.id));
    const marker=document.createElement('b');
    if(active.has(t.id)){
      marker.textContent=slot>=0?slot+1:'✓';
      marker.style.color=routes.colors[slot]||'';
    }
    const kind=document.createElement('small');
    kind.textContent=t.isEntity?'Entity':'Landmark';
    button.append(marker,t.name,kind);
    list.append(button);
    if(focused===t.id) button.focus({preventScroll:true});
  }
  list.scrollTop=scroll;
}
async function changeRoute(command){
  if(!routes) return;
  const snapshot=routes;
  try{
    const r=await fetch('/api/nav',{method:'POST',headers:{'Content-Type':'application/json'},
      body:JSON.stringify({...command,areaHash:snapshot.areaHash})});
    if(!r.ok) throw Error();
    const result=await r.json();
    if(routes===snapshot){
      routes.selected=result.selected;
      renderRoutes();
    }
  }catch{notifySave(false);}
  pollRoutes();
}
$('#routeSearch').oninput=renderRoutes;
$('#routeClear').onclick=()=>changeRoute({clear:true});
$('#routeList').onclick=e=>{
  const button=e.target.closest('button');
  if(button) changeRoute({toggle:button.dataset.target});
};

let autoRadarSave=Promise.resolve(), autoRadarPending=0;
function renderAutoRadar(settings){
  if(!settings||autoRadarPending) return;
  $$('[data-ar]').forEach(el=>{
    const key=el.dataset.ar;
    el.checked=!!settings[key];
    el.onchange=()=>{
      const value=el.checked;
      autoRadarPending++;
      autoRadarSave=autoRadarSave.then(()=>saveSetting('autoRadar',{[key]:value})).finally(()=>autoRadarPending--);
    };
  });
}

/* ── Guidance tab ── */
function renderGuidance(settings){
  if(!settings) return;
  $$('[data-gd]').forEach(el=>{
    const v=settings[el.dataset.gd];
    if(el.type==='checkbox') el.checked=!!v; else if(v!=null) el.value=v;
  });
}
function wireGuidance(){
  $$('[data-gd]').forEach(el=>el.addEventListener('change',()=>{
    const v=el.type==='checkbox'?el.checked:parseFloat(el.value);
    if(!Number.isNaN(v)) saveSetting('guidance',{[el.dataset.gd]:v});
  }));
}

/* ── Character card ── */
let chWatch=[], chBuffSig='';
function renderCharacter(settings){
  if(!settings) return;
  $$('[data-ch]').forEach(el=>{
    const v=settings[el.dataset.ch];
    if(el.type==='checkbox') el.checked=!!v; else if(v!=null) el.value=v;
  });
  chWatch=settings.watchlist||[];
  renderBuffs();
}
function wireCharacter(){
  $$('[data-ch]').forEach(el=>el.addEventListener('change',()=>{
    const v=el.type==='checkbox'?el.checked:parseInt(el.value,10);
    if(!Number.isNaN(v)) saveSetting('character',{[el.dataset.ch]:v});
  }));
}
function renderBuffs(){
  const b=state&&state.buffs, watched=k=>chWatch.some(w=>w.toLowerCase()===k.toLowerCase());
  const keys=(b&&b.active||[]).map(x=>x.key).filter(k=>!watched(k)).sort();
  const status=!b?'Turn on Character helpers and enter the game to list your buffs.'
    :!b.available?'Not readable. The buff data does not match this game version.'
    :b.active.length?'':'No active buffs found.';
  const sig=JSON.stringify([chWatch,keys,status]);
  if(sig===chBuffSig) return;   // keep focus while nothing changed
  chBuffSig=sig;
  $('#chStatus').textContent=status;
  const chips=(box,list,label,next)=>$(box).replaceChildren(...list.map(k=>{
    const el=document.createElement('button');
    el.type='button'; el.className='chip'; el.textContent=k; el.setAttribute('aria-label',label+' '+k);
    el.onclick=()=>{ chWatch=next(k); saveSetting('character',{watchlist:chWatch}); renderBuffs(); };
    return el;
  }));
  chips('#chWatch',chWatch,'Stop watching',k=>chWatch.filter(w=>w!==k));
  chips('#chActive',keys,'Watch',k=>chWatch.length<20?[...chWatch,k]:chWatch);
}

/* ── ground-item pricing (nested object: POST the whole {groundItems}) ── */
let gi = null;
function renderGround(){
  if(!gi) return;
  $$('[data-gi]').forEach(el=>{
    const k=el.dataset.gi;
    if(el.type==='checkbox') el.checked=!!gi[k];
    else if(gi[k]!==undefined && gi[k]!==null) el.value=gi[k];
  });
  const cats=new Set((gi.categories||[]).map(c=>(c||'').toLowerCase()));
  $$('#giCats .chip').forEach(c=>c.setAttribute('aria-pressed',c.classList.toggle('on',cats.has(c.dataset.gicat.toLowerCase()))));
  syncLoot();
}
function saveGround(){ if(gi) saveSetting('groundItems', gi); }
function wireGround(){
  $$('[data-gi]').forEach(el=>{
    const k=el.dataset.gi;
    if(el.type==='checkbox') el.onchange=()=>{ gi=gi||{}; gi[k]=el.checked; saveGround(); };
    else if(el.type==='text') el.onchange=()=>{ gi=gi||{}; gi[k]=el.value.trim(); saveGround(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ gi=gi||{}; gi[k]=v; saveGround(); } };
  });
  $$('#giCats .chip').forEach(c=>c.onclick=()=>{
    c.setAttribute('aria-pressed',c.classList.toggle('on'));
    gi=gi||{};
    gi.categories=$$('#giCats .chip.on').map(x=>x.dataset.gicat);
    syncLoot(); saveGround();
  });
}
/* ── hover price chip (nested object: POST the whole {hoverPrice}) ── */
let ih=null;
let rare=null;
function renderRareScoring(){
  if(!rare) return;
  $$('[data-rare]').forEach(el=>{
    const k=el.dataset.rare;
    if(el.type==='checkbox') el.checked=!!rare[k]; else el.value=rare[k];
    el.onchange=()=>{rare[k]=el.type==='checkbox'?el.checked:parseFloat(el.value)||1;saveSetting('rareScoring',rare);};
  });
}
const IH_TYPES=[['Belts','Belts'],['Rings','Rings'],['Amulets','Amulets'],['Helmets','Helmets'],['BodyArmours','Body armours'],['Gloves','Gloves'],['Boots','Boots'],['Shields','Shields'],['Quivers','Quivers'],['Wands','Wands'],['Staves','Staves'],['Flasks','Flasks and charms'],['Charm','Charms']];
const IH_CURRENCIES=['exalted','chaos','divine','annul','regal','alch','vaal','aug','transmute','mirror'];
const ihHas=(r,q)=>(r.rarities||[]).some(x=>x.toLowerCase()===q.toLowerCase());
function saveItemHighlights(){ if(ih) saveSetting('itemHighlight',ih); }
function renderItemHighlights(){
  if(!ih) return;
  $$('[data-ih]').forEach(el=>{el.checked=!!ih[el.dataset.ih];el.onchange=()=>{ih[el.dataset.ih]=el.checked;saveItemHighlights();};});
  const list=$('#ihRules'); if(!list) return;
  list.innerHTML=(ih.rules||[]).map((r,i)=>`<div class="mechrow" data-i="${i}">
    <div class="top"><label class="sw"><input type="checkbox" aria-label="Enable highlight rule" data-ihr="enabled"${r.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <input class="mname" data-ihr="name" value="${esc(r.name)}" aria-label="Rule name"><input type="color" aria-label="Highlight color" data-ihr="color" value="${esc(r.color)}"><button type="button" class="chip ih-delete" aria-label="Remove highlight rule">×</button></div>
    <div class="row"><div class="rl">Panel / badge</div><select aria-label="Highlight panel" data-ihr="scope">${[['Both','Vendor + stash'],['Npc','Vendor'],['Stash','Stash'],['Merchant','Player shop']].map(([v,l])=>`<option value="${v}"${r.scope===v?' selected':''}>${l}</option>`).join('')}</select><input class="mname" data-ihr="badge" value="${esc(r.badge)}" aria-label="Badge"></div>
    <input class="matchin" data-ihr="itemTypes" value="${esc((r.itemTypes||[]).join(', '))}" placeholder="Item types or base names, comma-separated (any if blank)">
    <div class="row"><div class="rl">Add item type</div><select class="ih-type" aria-label="Add item type"><option value="">Choose…</option>${IH_TYPES.map(([v,l])=>`<option value="${v}">${l}</option>`).join('')}</select></div>
    <div class="row"><div class="rl">Rarity<small>Any if none is selected.</small></div><div>${['Normal','Magic','Rare','Unique'].map(q=>{const on=ihHas(r,q);return `<button type="button" class="chip ih-rarity${on?' on':''}" aria-pressed="${on}" data-rarity="${q}">${q}</button>`;}).join(' ')}</div></div>
    ${r.scope==='Merchant'?`<div class="row"><div class="rl">Highest price<small>Only items sold for this currency. 0 = any price.</small></div><input class="numin" type="number" min="0" step="any" aria-label="Highest price" data-ihr="maxPrice" value="${r.maxPrice||0}"><select aria-label="Price currency" data-ihr="priceCurrency">${[...new Set([...IH_CURRENCIES,r.priceCurrency||'exalted'])].map(c=>`<option${(r.priceCurrency||'exalted')===c?' selected':''}>${esc(c)}</option>`).join('')}</select></div>`:''}
    <input class="matchin" data-ihr="modClauses" value="${esc((r.modClauses||[]).join(', '))}" placeholder="Mods: Life>=25+Resistance>=10, Spirit>=10">
    <div class="row"><div class="rl">Minimum sockets</div><input class="numin" type="number" min="0" max="6" aria-label="Minimum sockets" data-ihr="minSockets" value="${r.minSockets||0}"></div>
    </div>`).join('');
  $$('#ihRules .mechrow').forEach(row=>{
    const r=ih.rules[+row.dataset.i];
    row.querySelectorAll('[data-ihr]').forEach(el=>el.onchange=()=>{
      const k=el.dataset.ihr;
      if(el.type==='checkbox') r[k]=el.checked;
      else if(k==='maxPrice') r[k]=Math.max(0,parseFloat(el.value)||0);
      else if(el.type==='number') r[k]=Math.max(0,Math.min(6,parseInt(el.value,10)||0));
      else if(['itemTypes','modClauses'].includes(k)) r[k]=el.value.split(',').map(s=>s.trim()).filter(Boolean);
      else r[k]=el.value;
      if(k==='scope'){ if(r.scope!=='Merchant') r.maxPrice=0; renderItemHighlights(); }
      saveItemHighlights();
    });
    row.querySelector('.ih-type').onchange=e=>{
      const v=e.target.value; r.itemTypes=r.itemTypes||[];
      if(v&&!r.itemTypes.includes(v)) r.itemTypes.push(v);
      renderItemHighlights();saveItemHighlights();
    };
    row.querySelectorAll('.ih-rarity').forEach(el=>el.onclick=()=>{
      const q=el.dataset.rarity;
      r.rarities=ihHas(r,q)?r.rarities.filter(x=>x.toLowerCase()!==q.toLowerCase()):[...(r.rarities||[]),q];
      renderItemHighlights();saveItemHighlights();
    });
    row.querySelector('.ih-delete').onclick=()=>{ih.rules.splice(+row.dataset.i,1);renderItemHighlights();saveItemHighlights();};
  });
  $('#ihBelts').onclick=()=>{
    ih.rules=ih.rules||[]; if(ih.rules.length>=32) return;
    // Turning the feature on must not also start vendor and stash marks the user never asked for.
    if(!ih.enabled){ ih.enabled=true; ih.highlightNpc=false; ih.highlightStash=false; }
    ih.highlightMerchant=true;
    ih.rules.unshift({id:'rule-'+Date.now(),name:'Belt buyer',badge:'Belt',scope:'Merchant',enabled:true,color:'#33ff99',itemTypes:['Belts'],rarities:['Normal'],modClauses:[],minSockets:0,maxPrice:1,priceCurrency:'exalted'});
    renderItemHighlights();syncMasters();saveItemHighlights();
  };
  $('#ihAdd').onclick=()=>{
    ih.rules=ih.rules||[]; if(ih.rules.length>=32) return;
    ih.rules.push({id:'rule-'+Date.now(),name:'New rule',badge:'Item',scope:'Both',enabled:true,color:'#ffd926',itemTypes:[],rarities:[],modClauses:[],minSockets:0});
    renderItemHighlights();saveItemHighlights();
  };
}
let hover = null;
function renderHover(){
  if(!hover) return;
  $$('[data-hv]').forEach(el=>{
    const k=el.dataset.hv;
    if(el.type==='checkbox') el.checked=!!hover[k];
    else if(hover[k]!==undefined && hover[k]!==null) el.value=hover[k];
  });
}
function saveHover(){ if(hover) saveSetting('hoverPrice', hover); }
function wireHover(){
  $$('[data-hv]').forEach(el=>{
    const k=el.dataset.hv;
    if(el.type==='checkbox') el.onchange=()=>{ hover=hover||{}; hover[k]=el.checked; saveHover(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ hover=hover||{}; hover[k]=v; saveHover(); } };
  });
}
/* ── Waystone / Precursor Tablet analyzer (nested object: POST the whole {waystoneAnalyzer}) ── */
let wa = null, waLive = null;
function saveWaystone(){ if(wa) saveSetting('waystoneAnalyzer', wa); }
function waGroupsHtml(p, field, title){
  const clauses = p[field] || [];
  const groups = parseModGroups(clauses);
  const chips = groups ? groups.map((g,gi)=>(gi?' <b>OR</b> ':'')+`<div class="modgroup" data-group="${gi}" title="Alternative group">${g.map((t,ti)=>`<span class="modterm" title="${esc(t)}">${esc(modLabel(t))}<button type="button" class="wa-remove" data-field="${field}" data-group="${gi}" data-term="${ti}" title="Remove">×</button></span>`).join(' <b>AND</b> ')}</div>`).join('') : '';
  return `<div class="hint-row" style="margin-top:6px">${esc(title)}</div>
    <div class="modgroups">${chips||'<span class="hint-row">none</span>'}</div>
    <div class="modedit"><input class="matchin wa-pick" data-field="${field}" list="modVocab" placeholder="Search mod name, ID or enter a glob" autocomplete="off">
      <button type="button" class="chip wa-and" data-field="${field}">Add AND</button><button type="button" class="chip wa-or" data-field="${field}">Add OR</button></div>
    <input class="matchin wa-raw" data-field="${field}" value="${esc((clauses||[]).join(', '))}" placeholder="Raw clauses: comma = OR, + = AND, optional >=N / <=N">`;
}
function waModHtml(m, hideUses){
  const lines = (m.lines||[]).flatMap(l=>String(l).split('\n')).map(s=>s.trim()).filter(Boolean)
    .filter(l=>!(hideUses && /\buses? remaining$/i.test(l)));
  if(!lines.length) return `<div class="wa-mod" style="font-size:12px;padding:3px 0;border-top:1px solid var(--line-soft);color:var(--ink-dim)">Unrecognized mod</div>`;
  return `<div class="wa-mod" style="font-size:12px;padding:3px 0;border-top:1px solid var(--line-soft)">
    ${lines.map(esc).join('<br>')}${m.isIncomplete?'<div class="hint-row">Partial mod info</div>':''}
  </div>`;
}
function waCardHtml(a, estimate, profileLabel){
  if(!a) return '';
  const isWay = a.kind === 'Waystone';
  const parts = [isWay ? 'Waystone' : 'Tablet'];
  if (isWay) { if (a.tier != null) parts.push(`Tier ${a.tier}`); }
  else {
    if (a.tabletType) parts.push(a.tabletType);
    if (a.uses != null) parts.push(`${a.uses} use${a.uses===1?'':'s'}`);
  }
  if (a.itemLevel != null) parts.push(`ilvl ${a.itemLevel}`);
  const title = parts.join(' · ');
  const mods = (a.mods||[]).map(m=>waModHtml(m,a.uses!=null)).join('') ||
    `<div class="hint-row">${a.identified===false?'Unidentified — mods not read':'Mods not read'}</div>`;
  const estimateLine = estimate ? `<div style="font-size:12px;color:var(--ink-dim);margin:3px 0">Base estimate: ${esc(estimate)} (base item only, not mod-specific)</div>` : '';
  return `<div style="border:1px solid var(--line);border-radius:7px;padding:10px 12px;background:var(--panel2);margin:6px 0">
    <div style="display:flex;gap:8px;flex-wrap:wrap;align-items:center"><b>${esc(title)}</b>${profileLabel?`<span class="chip on" style="cursor:default">${esc(profileLabel)}</span>`:''}</div>
    ${estimateLine}
    ${mods}
  </div>`;
}
function renderWaystoneLive(){
  const hover=$('#waHover'), info=$('#waMatchInfo'), matches=$('#waMatches');
  if(!hover||!info||!matches) return;
  if(!wa?.enabled){
    hover.innerHTML='<span class="hint-row">Analyzer is off.</span>';
    info.textContent='—'; matches.innerHTML=''; return;
  }
  const h = waLive?.hover;
  hover.innerHTML = h?.analysis ? waCardHtml(h.analysis, h.baseEstimate, h.profileName||'') :
    '<span class="hint-row">Hover a Waystone or Precursor Tablet in inventory, stash or vendor.</span>';
  const rows = waLive?.matches || [];
  info.textContent = rows.length ? `${rows.length} match${rows.length===1?'':'es'}${waLive?.complete===false?' · partial scan':''}` : 'no matches';
  matches.innerHTML = rows.length ? rows.map(r=>waCardHtml(r.analysis, r.baseEstimate, `${r.profileName||r.badge||'match'} · ${r.panel}`)).join('') :
    '<span class="hint-row">No visible stash/vendor matches for the enabled profiles.</span>';
}
function wireWaGroups(row, p){
  row.querySelectorAll('.wa-raw').forEach(el=>el.onchange=()=>{
    const f=el.dataset.field; p[f]=el.value.split(',').map(s=>s.trim()).filter(Boolean); saveWaystone(); renderWaystone();
  });
  row.querySelectorAll('.wa-remove').forEach(b=>b.onclick=e=>{
    e.preventDefault(); const f=b.dataset.field; const groups=parseModGroups(p[f]); if(!groups) return;
    const gi=+b.dataset.group, ti=+b.dataset.term;
    if(groups[gi]) groups[gi].splice(ti,1);
    if(groups[gi]&&!groups[gi].length) groups.splice(gi,1);
    p[f]=groups.filter(g=>g.length).map(g=>g.join(' + ')); saveWaystone(); renderWaystone();
  });
  row.querySelectorAll('.wa-pick').forEach(pick=>{
    const field=pick.dataset.field;
    const commit=groups=>{ p[field]=groups.filter(g=>g.length).map(g=>g.join(' + ')); saveWaystone(); renderWaystone(); };
    const add=alternative=>{
      const term=pick.value.trim(); if(!term||/[+,]/.test(term)) return;
      const groups=parseModGroups(p[field])||[];
      const gi=alternative||!groups.length?groups.length:groups.length-1;
      if(gi===groups.length) groups.push([]);
      if(!groups[gi].some(t=>t.toLowerCase()===term.toLowerCase())) groups[gi].push(term);
      commit(groups);
    };
    const fieldSel=`[data-field="${field}"]`;
    row.querySelector('.wa-and'+fieldSel)?.addEventListener('click',()=>add(false));
    row.querySelector('.wa-or'+fieldSel)?.addEventListener('click',()=>add(true));
    pick.onkeydown=e=>{ if(e.key==='Enter'){ e.preventDefault(); add(false); } };
  });
}
function renderWaystone(){
  if(!wa) return;
  wa.profiles=wa.profiles||[];
  renderRatings();
  $$('[data-wa]').forEach(el=>{ el.checked=!!wa[el.dataset.wa]; });
  const host=$('#waProfiles'); if(!host) return;
  host.innerHTML = wa.profiles.length ? wa.profiles.map((p,i)=>`<div class="mechrow" data-wai="${i}">
    <div class="top">
      <label class="sw" title="enabled"><input type="checkbox" aria-label="Enable profile" data-wap="enabled"${p.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <input class="mname" data-wap="name" value="${esc(p.name||'')}" placeholder="Profile name">
      <input class="mname" data-wap="badge" value="${esc(p.badge||'')}" placeholder="Badge" style="max-width:90px">
      <input type="color" aria-label="Profile color" data-wap="color" value="${esc(p.color||'#FFD926')}">
      <button type="button" class="chip wa-del" aria-label="Remove profile" data-i="${i}" title="remove profile">×</button>
    </div>
    <div class="row"><div class="rl">Kind</div><select aria-label="Item kind" data-wap="kind" class="numin">${['Any','Waystone','Tablet'].map(k=>`<option${(p.kind||'Any')===k?' selected':''}>${k}</option>`).join('')}</select></div>
    <div class="row"><div class="rl">Min tier (Waystones)</div><input class="numin" type="number" min="0" max="16" aria-label="Minimum tier" data-wap="minTier" value="${p.minTier||0}"></div>
    <div class="row"><div class="rl">Tablet types (comma-separated)</div><input class="matchin" style="max-width:260px" data-wa-list="tabletTypes" value="${esc((p.tabletTypes||[]).join(', '))}" placeholder="Breach, Ritual, Overseer"></div>
    <div class="row"><div class="rl">Min uses (Tablets)</div><input class="numin" type="number" min="0" max="999" aria-label="Minimum uses" data-wap="minUses" value="${p.minUses||0}"></div>
    ${waGroupsHtml(p,'requiredModClauses','Required mods (OR groups; + = AND)')}
    ${waGroupsHtml(p,'avoidedModClauses','Avoided mods (NOT; any matching clause rejects)')}
  </div>`).join('') : '<span class="hint-row">No profiles yet. Add one to highlight matching stash/vendor items.</span>';
  $$('#waProfiles [data-wai]').forEach(row=>{
    const p=wa.profiles[+row.dataset.wai]; if(!p) return;
    row.querySelectorAll('[data-wap]').forEach(el=>el.onchange=()=>{
      const k=el.dataset.wap;
      if(el.type==='checkbox') p[k]=el.checked;
      else if(el.type==='number') p[k]=k==='minTier'?Math.max(0,Math.min(16,parseInt(el.value,10)||0)):Math.max(0,Math.min(999,parseInt(el.value,10)||0));
      else p[k]=el.value;
      saveWaystone(); renderWaystoneLive();
    });
    row.querySelectorAll('[data-wa-list]').forEach(el=>el.onchange=()=>{
      p[el.dataset.waList]=el.value.split(',').map(s=>s.trim()).filter(Boolean); saveWaystone();
    });
    row.querySelector('.wa-del').onclick=()=>{ wa.profiles.splice(+row.dataset.wai,1); renderWaystone(); saveWaystone(); };
    wireWaGroups(row,p);
  });
  renderWaystoneLive();
}
let waCatalog, waPage=0;
function renderRatings(){
  if(!waCatalog || !wa) return;
  const r=wa.ratings??={mods:{},colors:{}}, names=Object.keys(waCatalog.colors);
  $('#waPalette').innerHTML=names.map(n=>`<label><input type="color" value="${esc(r.colors[n]||waCatalog.colors[n])}" data-rating="${esc(n)}"> ${esc(n)}</label>`).join('');
  $$('#waPalette input').forEach(el=>el.onchange=()=>{
    const n=el.dataset.rating;
    if(el.value.toUpperCase()===waCatalog.colors[n].toUpperCase()) delete r.colors[n];
    else r.colors[n]=el.value;
    saveWaystone();
  });
  const query=$('#waSearch').value.toLowerCase().replace(/[_\s]/g,'');
  const matches=waCatalog.mods.filter(m=>m.search.includes(query)), start=waPage*12;
  $('#waCount').textContent=matches.length?`${start+1}–${Math.min(start+12,matches.length)} of ${matches.length}`:'No mods found';
  $('#waPrev').disabled=!start;
  $('#waNext').disabled=start+12>=matches.length;
  $('#waResults').innerHTML=matches.slice(start,start+12).map(m=>`<div class="row">
    <div class="rl" style="overflow-wrap:anywhere">${esc(m.id)}<small>Default · ${esc(m.ratings.join(' / ')||'Neutral')}</small></div>
    <select aria-label="${esc(m.id)}" data-mod="${esc(m.id)}">${['Default','Neutral',...names].map(n=>`<option${r.mods[m.id]===n?' selected':''}>${esc(n)}</option>`).join('')}</select>
  </div>`).join('');
  $$('#waResults select').forEach(el=>el.onchange=()=>{
    if(el.value==='Default') delete r.mods[el.dataset.mod];
    else r.mods[el.dataset.mod]=el.value;
    saveWaystone();
  });
}
function wireWaystone(){
  const status=$('#waStatus'), json=$('#waJson');
  $('#waRatings').ontoggle=async e=>{
    if(!e.target.open || waCatalog) return;
    try{
      const data=await getJSON('/api/waystone-ratings');
      for(const m of data.mods) m.search=(m.id+' '+m.stats.join(' ')).toLowerCase().replace(/[_\s]/g,'');
      waCatalog=data;
      status.textContent='';
      renderRatings();
    }catch{ status.textContent='Cannot load ratings. Close and reopen to retry.'; }
  };
  $('#waSearch').oninput=()=>{ waPage=0; renderRatings(); };
  $('#waPrev').onclick=()=>{ if(waPage>0) waPage--; renderRatings(); };
  $('#waNext').onclick=()=>{ if(waCatalog) waPage++; renderRatings(); };
  $('#waExport').onclick=()=>{
    if(!wa?.ratings) return;
    json.value=JSON.stringify(wa.ratings); json.select(); status.textContent='Copy the selected JSON.';
  };
  $('#waReset').onclick=()=>{
    if(!wa) return;
    wa.ratings={mods:{},colors:{}}; renderRatings(); saveWaystone(); status.textContent='Defaults restored.';
  };
  $('#waImport').onclick=()=>{
    if(!waCatalog || !wa) return;
    const object=v=>v && typeof v==='object' && !Array.isArray(v);
    try{
      if(json.value.length>262144) throw 0;
      const r=JSON.parse(json.value), ids=new Set(waCatalog.mods.map(m=>m.id)), names=Object.keys(waCatalog.colors);
      if(!object(r)||!object(r.colors)||!object(r.mods)||Object.keys(r).length!==2||Object.keys(r.mods).length>4096||
        Object.entries(r.colors).some(([n,c])=>!names.includes(n)||typeof c!=='string'||!/^#[0-9a-f]{6}$/i.test(c))||
        Object.entries(r.mods).some(([id,n])=>!ids.has(id)||!(n==='Neutral'||names.includes(n)))) throw 0;
      wa.ratings=r; renderRatings(); saveWaystone(); status.textContent='Ratings imported.';
    }catch{ status.textContent='Invalid or oversized ratings JSON. No changes made.'; }
  };
  $('#waAddProfile')?.addEventListener('click',()=>{
    if(!wa) return;
    wa.profiles=wa.profiles||[];
    if(wa.profiles.length>=32) return;
    wa.profiles.push({id:'wa-'+Date.now(),name:'New profile',badge:'WAY',enabled:true,color:'#FFD926',kind:'Any',minTier:0,tabletTypes:[],minUses:0,requiredModClauses:[],avoidedModClauses:[]});
    renderWaystone(); saveWaystone();
  });
  $$('[data-wa]').forEach(el=>el.addEventListener('change',()=>{
    if(!wa) return; wa[el.dataset.wa]=el.checked; saveWaystone(); renderWaystoneLive();
  }));
}
async function pollWaystone(){
  if(activeTab!=='value') return;
  try{ waLive=await getJSON('/api/waystone'); }catch(e){ waLive=null; }
  renderWaystoneLive();
}
let sv = null;
function renderStashValue(){
  if(!sv) return;
  $$('[data-sv]').forEach(el=>{
    const key=el.dataset.sv;
    if(el.type==='checkbox') el.checked=!!sv[key];
    else if(sv[key]!==undefined) el.value=sv[key];
  });
}
function wireStashValue(){
  $$('[data-sv]').forEach(el=>el.addEventListener('change',()=>{
    if(!sv)return;
    const value=el.type==='checkbox'?el.checked:Number(el.value);
    if(el.type!=='checkbox'&&!Number.isFinite(value))return;
    sv[el.dataset.sv]=value;
    saveSetting('stashValue',sv);
  }));
}
/* ── live pricing status: shows the resolved league + load state, and uses the detected league as the
      placeholder in the (blank = auto-detect) league field so the user can see what auto-detect picked. ── */
async function pollPrices(){
  try{
    const p = await getJSON('/api/prices');
    const st = $('#priceStatus'); const lg = $('#giLeague');
    if(lg && p.league) lg.placeholder = p.league + ' (auto)';
    if(st){
      st.textContent = p.loaded
        ? `${p.league||'?'} — ${p.count||0} items loaded${p.stale?' (stale)':''}${p.refreshing?' · refreshing…':''}`
        : (p.status||'loading…');
      st.style.color = p.loaded && !p.stale ? 'var(--good, #3ddc97)' : 'var(--ink-dim)';
    }
  }catch(e){}
}
/* ── monolith (expedition) rewards (nested object: POST the whole {monoliths}) ── */
let mono = null;
function renderMono(){
  if(!mono) return;
  $$('[data-mono]').forEach(el=>{
    const k=el.dataset.mono;
    if(el.type==='checkbox') el.checked=!!mono[k];
    else if(mono[k]!==undefined && mono[k]!==null) el.value=mono[k];
  });
}
function saveMono(){ if(mono) saveSetting('monoliths', mono); }
function wireMono(){
  $$('[data-mono]').forEach(el=>{
    const k=el.dataset.mono;
    if(el.type==='checkbox') el.onchange=()=>{ mono=mono||{}; mono[k]=el.checked; saveMono(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ mono=mono||{}; mono[k]=v; saveMono(); } };
  });
}
/* ── currency exchange guide (nested object: POST the whole {currencyExchange}) ── */
let ce = null;
function renderExchange(){
  if(!ce) return;
  $$('[data-ce]').forEach(el=>{
    const k=el.dataset.ce;
    if(el.type==='checkbox') el.checked=!!ce[k];
    else if(ce[k]!==undefined && ce[k]!==null) el.value=ce[k];
  });
  renderExchangeLive();
}
function saveExchange(){ if(ce) saveSetting('currencyExchange', ce); }
function wireExchange(){
  $$('[data-ce]').forEach(el=>{
    const k=el.dataset.ce;
    if(el.type==='checkbox') el.onchange=()=>{ ce=ce||{}; ce[k]=el.checked; saveExchange(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ ce=ce||{}; ce[k]=v; saveExchange(); } };
  });
}
function renderExchangeLive(){
  const box=$('#ceLive'); if(!box) return;
  const ec=state&&state.currencyExchange;
  if(!ec||!ec.open){
    box.innerHTML='<div class="hint-row">Open the Currency Exchange in game to see the offered ladder, whole-lot fill and reverse reference.</div>';
    return;
  }
  const g=ec.guide;
  const num=v=>(v||0).toLocaleString();
  const line=(k,v)=>'<div class="kv'+(k==='Whole-lot fill'?' fill':'')+'" style="gap:8px;flex-wrap:wrap"><span>'+k+'</span><span>'+v+'</span></div>';
  const rows=[];
  if(g){
    rows.push(['I Have quantity (in-game)', ec.haveQty>0?num(ec.haveQty):'not entered']);
    rows.push(['Best offered rate', esc(g.bestRateText||'—')+' &middot; depth '+num(g.depth)]);
    if(g.fill&&g.fill.text)
      rows.push(['Whole-lot fill', esc(g.fill.avgRateText||'—')+' &middot; '+esc(g.fill.text)]);
    if((g.wantedBestRate||0)>0)
      rows.push(['Wanted reverse (reference only)', esc(g.wantedBestRateText||'—')+' &middot; depth '+num(g.wantedDepth)+' &middot; not executable']);
    if(g.flags) rows.push(['Status', esc(g.flags)]);
  } else if(ec.summary||ec.fillNote){
    rows.push(['Summary', esc(ec.summary||'Exchange open')+(ec.fillNote?' &middot; '+esc(ec.fillNote):'')]);
  }
  let html=rows.map(([k,v])=>line(k,v)).join('');
  const ladder=(list,label)=>{
    if(!list||!list.length) return '';
    let h='<div class="hint-row">'+label+'</div>';
    for(const r of list)
      h+=line(esc((r.get||0)+':'+(r.give||0)),'stock '+num(r.stock)+' &middot; cum '+num(r.cum));
    return h;
  };
  html+=ladder(ec.offered,'Offered ladder (executable) — rate want:have');
  html+=ladder(ec.wanted,'Wanted reverse (reference only, not executable) — rate want:have');
  if(g&&g.history&&g.history.length){
    html+='<div class="hint-row">Recent observations (UTC, newest first)</div>';
    for(const h of g.history.slice().reverse()){
      const t=esc((h.atUtc||'').replace('T',' ').slice(11,19));
      const fill=esc(h.fillText||h.fillStatus||'—');
      const rev=(h.wantedBestRateText&&h.wantedBestRateText!=='—')?' &middot; rev '+esc(h.wantedBestRateText)+' (depth '+num(h.wantedDepth)+')':'';
      html+=line(t+' &middot; '+fill,'Best '+esc(h.bestRateText||'—')+' &middot; depth '+num(h.depth)+rev);
    }
  }
  if(g&&g.caveat) html+='<div class="hint-row" style="margin-top:8px">'+esc(g.caveat)+'</div>';
  box.innerHTML=html;
}
/* ── Ritual Reward Advisor (settings only; live advice is computed and drawn by the overlay) ── */
let ra = null;
function renderRitualAdvisor(){
  if(!ra) return;
  $$('[data-ra]').forEach(el=>{
    const k=el.dataset.ra;
    if(el.type==='checkbox') el.checked=!!ra[k];
    else if(ra[k]!==undefined && ra[k]!==null) el.value=ra[k];
  });
}
function wireRitualAdvisor(){
  $$('[data-ra]').forEach(el=>{
    el.onchange=()=>{
      if(!ra) ra={};
      const k=el.dataset.ra;
      if(el.type==='checkbox') ra[k]=el.checked;
      else { const v=parseFloat(el.value); if(!Number.isFinite(v)||v<0) return; ra[k]=v; }
      saveSetting('ritualAdvisor',ra).then(renderRitualAdvisor);
    };
  });
}
function notifySave(ok){
  const notice=$('.notice');
  notice.classList.toggle('error',!ok);
  notice.textContent=ok?'Saved':'Could not save changes';
  clearTimeout(notice.timer);
  notice.timer=setTimeout(()=>notice.textContent='',ok?1400:4500);
}
async function saveSetting(key,val){
  try{
    const response=await fetch('/api/settings',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({[key]:val})});
    notifySave(response.ok);
  }catch{notifySave(false);}
}
function wireSettings(){
  $$('[data-set]').forEach(el=>{
    const k=el.dataset.set;
    if(el.type==='checkbox') el.onchange=()=>saveSetting(k,el.checked);
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)) saveSetting(k,v); };
  });
}
const HK_KEYS=['None','F1','F2','F3','F4','F5','F6','F7','F8','F9','F10','F11','F12',
  'Insert','Home','End','PageUp','PageDown','Pause',
  'Numpad0','Numpad1','Numpad2','Numpad3','Numpad4','Numpad5','Numpad6','Numpad7','Numpad8','Numpad9'];
let hotkeys=null;
function updateHotkeyLabels(){
  $$('[data-hk-label]').forEach(el=>{ const v=hotkeys?.[el.dataset.hkLabel]; if(v) el.textContent=v; });
}
function notifyHotkeyRejected(el,prev){
  el.value=prev[el.dataset.hk]||'';
  const notice=$('.notice');
  notice.classList.add('error');
  notice.textContent='This key is already in use.';
  clearTimeout(notice.timer);
  notice.timer=setTimeout(()=>notice.textContent='',4500);
}
function wireHotkeys(){
  $$('[data-hk]').forEach(el=>{
    el.replaceChildren(...HK_KEYS.map(k=>new Option(k,k)));
    el.onchange=async()=>{
      if(!hotkeys) return;
      const prev={...hotkeys};
      const next={...hotkeys,[el.dataset.hk]:el.value};
      try{
        const response=await fetch('/api/settings',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({hotkeys:next})});
        const j=await response.json();
        if(!response.ok || !(j.applied||[]).includes('hotkeys')){ notifyHotkeyRejected(el,prev); return; }
        hotkeys=j.settings?.hotkeys||next;
        $$('[data-hk]').forEach(sel=>{ if(hotkeys[sel.dataset.hk]!==undefined) sel.value=hotkeys[sel.dataset.hk]; });
        updateHotkeyLabels();
        notifySave(true);
      }catch{ el.value=prev[el.dataset.hk]||''; notifySave(false); }
    };
  });
}

let hpBars=null, terrain=null;
const esc=s=>(s||'').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
const pct=o=>Math.round((o==null?1:o)*100);

/* ── SVG icon library (served by /api/icons): drives both the in-page previews and the picker grid. ── */
let ICONS=[]; const ICONMAP={};
async function loadIcons(){
  try{ ICONS=await getJSON('/api/icons')||[]; }catch(e){ ICONS=[]; }
  for(const k in ICONMAP) delete ICONMAP[k];
  ICONS.forEach(d=>ICONMAP[(d.name||'').toLowerCase()]=d);
}
const iconDef=name=>ICONMAP[(name||'').toLowerCase()]||null;
function iconSvg(name,color){
  const d=iconDef(name); if(!d) return '';
  const c=color||'currentColor';
  return `<svg viewBox="${d.viewBox}" preserveAspectRatio="xMidYMid meet">`
    + (d.paths||[]).map(p=>`<path d="${esc(p)}" fill="${c}"/>`).join('') + `</svg>`;
}
function pickerHtml(name,color){
  const d=iconDef(name), nm=d?d.name:(name||'Circle');
  return `<button class="iconpick" data-val="${esc(nm)}"><span class="ipreview" style="color:${color||'var(--ink)'}">`
    + iconSvg(nm,color) + `</span><span class="ipname">${esc(nm)}</span><span class="ipcar">▾</span></button>`;
}
function refreshPicker(pk,name,color){
  const d=iconDef(name), nm=d?d.name:(name||'Circle');
  pk.dataset.val=nm;
  const pv=pk.querySelector('.ipreview'); pv.style.color=color||'var(--ink)'; pv.innerHTML=iconSvg(nm,color);
  pk.querySelector('.ipname').textContent=nm;
}
let _iconPop=null;
function ensureIconPop(){
  if(_iconPop) return _iconPop;
  _iconPop=document.createElement('div'); _iconPop.id='iconPop'; document.body.appendChild(_iconPop);
  document.addEventListener('mousedown',e=>{
    if(_iconPop.classList.contains('open') && !_iconPop.contains(e.target) && !e.target.closest('.iconpick')) _iconPop.classList.remove('open');
  });
  return _iconPop;
}
function openIconPicker(anchor,current,cb){
  const pop=ensureIconPop();
  pop.innerHTML='<div class="ipop-grid">'+ICONS.map(d=>
    `<button class="ipop-cell${d.name.toLowerCase()===(current||'').toLowerCase()?' sel':''}" data-n="${esc(d.name)}" title="${esc(d.name)}">`
    + iconSvg(d.name) + `<span class="cn">${esc(d.name)}</span></button>`).join('')+'</div>';
  pop.querySelectorAll('.ipop-cell').forEach(c=>c.onclick=()=>{ pop.classList.remove('open'); cb(c.dataset.n); anchor.focus(); });
  pop.classList.add('open');
  const r=anchor.getBoundingClientRect(), pw=pop.offsetWidth, ph=pop.offsetHeight;
  let left=Math.min(r.left, innerWidth-8-pw), top=r.bottom+4;
  if(top+ph>innerHeight-8) top=Math.max(8, r.top-4-ph);
  pop.style.left=Math.max(8,left)+'px'; pop.style.top=top+'px';
  pop.onkeydown=e=>{if(e.key==='Escape'){pop.classList.remove('open');anchor.focus();}};
  (pop.querySelector('.sel')||pop.querySelector('button'))?.focus();
}
const saveHpBars=()=>{ if(hpBars) saveSetting('hpBars',hpBars); };

function renderHpBars(){
  if(!hpBars) return;
  $$('[data-hp]').forEach(el=>{ if(hpBars[el.dataset.hp]!==undefined) el.value=hpBars[el.dataset.hp]; });
  $$('[data-hpcolor]').forEach(el=>{ el.value=hpBars[el.dataset.hpcolor]||'#ffffff'; });
}
function wireHpBars(){
  $$('[data-hp]').forEach(el=>{ el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)&&hpBars){ hpBars[el.dataset.hp]=v; saveHpBars(); } }; });
  $$('[data-hpcolor]').forEach(el=>{ el.onchange=()=>{ if(hpBars){ hpBars[el.dataset.hpcolor]=el.value; saveHpBars(); } }; });
}

/* ── terrain color/transparency (POSTs the whole {terrain} object; rebuilds the terrain bitmap) ── */
const saveTerrain=()=>{ if(terrain) saveSetting('terrain',terrain); };
function renderTerrain(){
  if(!terrain) return;
  $$('[data-tcolor]').forEach(el=>{ el.value=terrain[el.dataset.tcolor]||'#ffffff'; });
  $$('[data-topacity]').forEach(el=>{ el.value=Math.round((terrain[el.dataset.topacity]??1)*100); });
  $$('[data-topv]').forEach(el=>{ el.textContent=Math.round((terrain[el.dataset.topv]??1)*100)+'%'; });
}
function wireTerrain(){
  $$('[data-tcolor]').forEach(el=>{ el.onchange=()=>{ if(terrain){ terrain[el.dataset.tcolor]=el.value; saveTerrain(); } }; });
  $$('[data-topacity]').forEach(el=>{
    const k=el.dataset.topacity, v=$(`[data-topv="${k}"]`);
    el.oninput=()=>{ if(v) v.textContent=el.value+'%'; };
    el.onchange=()=>{ if(terrain){ terrain[k]=(+el.value)/100; saveTerrain(); } };
  });
}

/* ── Rules tab: unified Display Rules + Hidden cull patterns ── */
let hidden=[], drules=[];
async function postHidden(body){ try{ const response=await fetch('/api/hidden',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}); notifySave(response.ok); }catch(e){notifySave(false);} }
async function loadFilters(){
  await loadModVocab();   // populate the mods autocomplete BEFORE rendering rule rows reference it
  await loadDrules();
  try{ const h=await getJSON('/api/hidden'); hidden=h.patterns||[]; }catch(e){ hidden=[]; }
  renderHidden();
}
/* The persistent monster-mod catalog feeds the <datalist> the Mods matcher autocompletes against, so
   you can pick a known aura/buff id instead of recalling it. Refreshed each time the Rules tab loads. */
let modLabelMap=new Map();
async function loadModVocab(){
  let entries=[];
  try{
    const r=await getJSON('/api/mods');
    entries=r.entries||((r.mods||[]).map(id=>({id,label:id})));
  }catch(_){}
  let dl=document.getElementById('modVocab');
  if(!dl){ dl=document.createElement('datalist'); dl.id='modVocab'; document.body.appendChild(dl); }
  dl.replaceChildren(...entries.map(m=>new Option(m.label,m.id)));
  modLabelMap=new Map(entries.map(m=>[m.id.toLowerCase(),m.label]));
}
function modLabel(term){ return modLabelMap.get(term.toLowerCase())||term; }
// Return null for a malformed saved expression. Its raw editor remains available and other edits
// leave the expression intact, preserving the matcher's fail-closed semantics.
function parseModGroups(mods){
  const clauses=(mods||[]).filter(s=>s!=='');
  if(clauses.some(s=>typeof s!=='string')) return null;
  const groups=clauses.map(s=>s.split('+').map(t=>t.trim()));
  return groups.some(g=>g.some(t=>!t))?null:groups;
}
function modRuleSummary(mods){
  const groups=parseModGroups(mods);
  return groups?groups.map(g=>g.map(modLabel).join(' AND ')).join(' OR '):(mods||[]).join(', ');
}
function modBuilderHtml(r){
  const groups=parseModGroups(r.mods);
  if(!groups) return '<div class="hint-row">Correct the raw mod expression to edit its groups.</div>';
  const active=Math.max(0,Math.min(r._modGroup??groups.length-1,groups.length-1));
  const chips=groups.map((g,gi)=>(gi?' <b>OR</b> ':'')+`<div class="modgroup${gi===active?' active':''}" data-group="${gi}" title="Select this alternative">${g.map((t,ti)=>`<span class="modterm" title="${esc(t)}">${esc(modLabel(t))}<button type="button" class="mod-remove" data-group="${gi}" data-term="${ti}" title="Remove ${esc(t)}">×</button></span>`).join(' <b>AND</b> ')}</div>`).join('');
  return `<div class="modgroups">${chips||'<span class="hint-row">Any monster mods</span>'}</div>
    <div class="modedit"><input class="matchin mod-pick" list="modVocab" placeholder="Search mod name, ID or enter a glob" autocomplete="off">
      <button type="button" class="chip mod-and">Add AND</button><button type="button" class="chip mod-or">Add OR</button></div>`;
}
function wireModBuilder(row,r,save){
  const picker=row.querySelector('.mod-pick');
  if(!picker) return;
  const commit=groups=>{ r.mods=groups.filter(g=>g.length).map(g=>g.join(' + ')); renderDrules(); save(); };
  const add=alternative=>{
    const term=picker.value.trim();
    if(!term||/[+,]/.test(term)) return;
    const groups=parseModGroups(r.mods)||[];
    const gi=alternative||!groups.length?groups.length:Math.max(0,Math.min(r._modGroup??groups.length-1,groups.length-1));
    if(gi===groups.length) groups.push([]);
    if(!groups[gi].some(t=>t.toLowerCase()===term.toLowerCase())) groups[gi].push(term);
    r._modGroup=gi; commit(groups);
  };
  row.querySelector('.mod-and').onclick=()=>add(false);
  row.querySelector('.mod-or').onclick=()=>add(true);
  picker.onkeydown=e=>{ if(e.key==='Enter'){e.preventDefault();add(false);} };
  row.querySelectorAll('.modgroup').forEach(g=>g.onclick=()=>{r._modGroup=+g.dataset.group;renderDrules();});
  row.querySelectorAll('.mod-remove').forEach(b=>b.onclick=e=>{
    e.stopPropagation(); const groups=parseModGroups(r.mods); if(!groups) return;
    const gi=+b.dataset.group; groups[gi].splice(+b.dataset.term,1);
    if(!groups[gi].length) groups.splice(gi,1);
    r._modGroup=Math.max(0,Math.min(gi,groups.length-1)); commit(groups);
  });
}

/* ── Display Rules: the unified ordered ruleset. The page holds the array, edits it, and re-POSTs
   the WHOLE list on any change (add / remove / reorder / toggle / field) — same pattern styles used. ── */
const DR_CATS=['Monster','Chest','Npc','Object','Other','Transition','Player','Tile'];
const DR_SELECTS=[['rarity','Rarity',['Normal','Magic','Rare','Unique']],['reaction','Reaction',['Hostile','Friendly']],
  ['life','Life',['Alive','Dead']],['chest','Chest',['Opened','Unopened']],['poi','POI',['Yes','No']],['encounter','Encounter',['Active','Complete']]];
let drSave=Promise.resolve();
async function saveDrules(){
  const body=JSON.stringify({rules:drules.map(({_open,_modGroup,...rule})=>rule)});
  drSave=drSave.catch(()=>{}).then(()=>fetch('/api/display-rules',{method:'POST',headers:{'Content-Type':'application/json'},body}));
  try{notifySave((await drSave).ok);}catch(e){notifySave(false);}
}
async function loadDrules(){
  try{
    await drSave;
    const r=await getJSON('/api/display-rules');
    if(!Array.isArray(r.rules)) throw Error('Invalid rules');
    drules=r.rules;
    $('#drAdd').disabled=$('#drPick').disabled=false;
    renderDrules();
  }catch(e){
    $('#ruleInfo').textContent='Could not load rules. Reload to retry.';
  }
}
function drSel(f,l,o,cur){ return `<label class="drsel">${l}<select class="dr-cond" data-f="${f}"><option value=""${!cur?' selected':''}>any</option>`
  +o.map(x=>`<option${cur===x?' selected':''}>${x}</option>`).join('')+`</select></label>`; }
/* Concise matcher→action summary shown on the collapsed row so the list stays scannable. */
function drSummary(r){
  const p=[];
  p.push((r.categories&&r.categories.length)?r.categories.join('/'):'any type');
  if(r.match&&r.match.length) p.push('“'+r.match.join(', ')+'”');
  if(r.mods&&r.mods.length) p.push('mods: '+modRuleSummary(r.mods));
  ['rarity','reaction','life','chest','poi','encounter'].forEach(f=>{ if(r[f]) p.push(r[f]); });
  return esc(p.join(' · '));
}
function drRow(r,i){
  const open=!!r._open, cats=r.categories||[];
  const badges=(r.hide?'<span class="drbadge hide">hide</span>':'')
    +(r.navigable?'<span class="drbadge">path</span>':'');
  const body=open?`<div class="drbody">
      <div class="ruleFields">
        <label>Rule name<input class="matchin dr-name" value="${esc(r.name)}" placeholder="Name"></label>
        <label>Metadata terms<input class="matchin dr-match" placeholder="Comma-separated, blank matches any" value="${esc((r.match||[]).join(', '))}"></label>
      </div>
      ${modBuilderHtml(r)}
      <input class="matchin dr-mods" aria-label="Raw monster mod expression" placeholder="Raw mods: Fire+Projectiles (AND), ManaSiphon (OR)" value="${esc((r.mods||[]).join(', '))}">
      <div class="mcats"><span class="mcats-lbl">Type</span>${DR_CATS.map(c=>
        `<label class="catchip${cats.includes(c)?' on':''}"><input type="checkbox" class="dr-cat" data-cat="${c}"${cats.includes(c)?' checked':''}>${c}</label>`).join('')}</div>
      <div class="drconds">${DR_SELECTS.map(([f,l,o])=>drSel(f,l,o,r[f])).join('')}</div>
      <h4>Marker &amp; routing</h4>
      <div class="ctl">
        <label class="drflag dr-hideflag" title="hide matching entities entirely"><input type="checkbox" class="dr-hide"${r.hide?' checked':''}> Hide</label>
        ${pickerHtml(r.shape,r.color)}
        <input type="color" class="dr-color" aria-label="Marker color" value="${r.color||'#ffffff'}">
        <input type="range" class="op dr-op" aria-label="Marker opacity" min="0" max="100" value="${pct(r.opacity)}"><span class="opv">${pct(r.opacity)}%</span>
        <input type="number" class="numin sz dr-size" aria-label="Marker size" step="0.1" min="0.5" value="${r.size}">
        <input class="mname dr-label" style="flex:1;min-width:70px" value="${esc(r.label||'')}" placeholder="label (optional)">
        <label class="drflag" title="qualify as an auto-path navigation target"><input type="checkbox" class="dr-nav"${r.navigable?' checked':''}> Auto-path</label>
      </div>
    </div>`:'';
  return `<div class="mechrow drrow${r.hide?' hideon':''}${open?' open':''}${r.enabled?'':' off'}" data-i="${i}">
    <div class="drhead">
      <label class="sw" title="enabled"><input type="checkbox" class="dr-en" aria-label="Enable ${esc(r.name||'rule')}"${r.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <button class="drcaret" aria-label="Edit ${esc(r.name||'rule')}" aria-expanded="${open}">${open?'▾':'▸'}</button>
      <span class="drswatch" style="color:${r.color||'#fff'}">${r.hide?'':iconSvg(r.shape,r.color)}</span>
      <div><span class="drnm">${esc(r.name||'(unnamed)')}</span><span class="drsum">${drSummary(r)}</span></div>
      <span class="drbadges">${badges}</span>
      <span class="drord"><button class="ordbtn dr-up" title="higher precedence">▲</button><button class="ordbtn dr-dn" title="lower precedence">▼</button></span>
      <button class="delbtn dr-del" aria-label="Remove ${esc(r.name||'rule')}" title="Remove rule">✕</button>
    </div>
    ${body}
  </div>`;
}
function renderDrules(){
  const host=$('#drList'); if(!host) return;
  const q=$('#ruleSearch').value.toLowerCase().trim();
  const terms=mechanics[activeTab];
  const rows=[];
  drules.forEach((r,i)=>{
    const text=[r.name,r.label,...(r.match||[]),...(r.categories||[]),...(r.mods||[])].join(' ').toLowerCase();
    if(terms && !terms.some(t=>text.includes(t.toLowerCase()))) return;
    if(text.includes(q)) rows.push(drRow(r,i));
  });
  $('#ruleCard').classList.toggle('filtered',!!terms||!!q);
  $('#ruleInfo').textContent=rows.length+' of '+drules.length+' rules · '+(terms||q?'Change priority in the full Display rules list.':'First match wins. Expand a rule to edit it.');
  host.innerHTML=rows.join('')||'<div class="empty">No matching rules</div>';
  $$('#drList .drrow').forEach(row=>{
    const i=+row.dataset.i, r=drules[i]; if(!r) return;
    const save=saveDrules;
    // Header (always present): click anywhere except a control toggles expand.
    row.querySelector('.drhead').onclick=e=>{ if(e.target.closest('input,button,select,label,.drord')) return; r._open=!r._open; renderDrules(); };
    row.querySelector('.drcaret').onclick=()=>{
      row.querySelector('.drhead').click();
      host.querySelector('[data-i="'+i+'"] .drcaret')?.focus({preventScroll:true});
    };
    row.querySelector('.dr-en').onchange=e=>{ r.enabled=e.target.checked; row.classList.toggle('off',!r.enabled); save(); };
    row.querySelector('.dr-up').onclick=()=>{ if(i>0){ const t=drules[i-1]; drules[i-1]=drules[i]; drules[i]=t; renderDrules(); save(); } };
    row.querySelector('.dr-dn').onclick=()=>{ if(i<drules.length-1){ const t=drules[i+1]; drules[i+1]=drules[i]; drules[i]=t; renderDrules(); save(); } };
    row.querySelector('.dr-del').onclick=()=>{ drules.splice(i,1); renderDrules(); save(); };
    if(!r._open) return; // body controls only exist when expanded
    const pk=row.querySelector('.iconpick');
    row.querySelector('.dr-name').onchange=e=>{ r.name=e.target.value; save(); };
    row.querySelector('.dr-match').onchange=e=>{ r.match=e.target.value.split(',').map(s=>s.trim()).filter(Boolean); save(); };
    row.querySelector('.dr-mods').onchange=e=>{ r.mods=e.target.value.split(',').map(s=>s.trim()).filter(Boolean); delete r._modGroup; renderDrules(); save(); };
    wireModBuilder(row,r,save);
    row.querySelectorAll('.dr-cat').forEach(cb=>cb.onchange=()=>{ r.categories=[...row.querySelectorAll('.dr-cat:checked')].map(c=>c.dataset.cat); cb.closest('.catchip').classList.toggle('on',cb.checked); save(); });
    row.querySelectorAll('.dr-cond').forEach(sel=>sel.onchange=()=>{ r[sel.dataset.f]=sel.value||null; save(); });
    row.querySelector('.dr-hide').onchange=e=>{ r.hide=e.target.checked; row.classList.toggle('hideon',r.hide); save(); };
    pk.onclick=()=>openIconPicker(pk,r.shape,n=>{ r.shape=n; refreshPicker(pk,n,r.color); save(); });
    row.querySelector('.dr-color').onchange=e=>{ r.color=e.target.value; refreshPicker(pk,r.shape,r.color); save(); };
    const op=row.querySelector('.dr-op'),opv=row.querySelector('.opv'); op.oninput=()=>opv.textContent=op.value+'%'; op.onchange=()=>{ r.opacity=(+op.value)/100; save(); };
    row.querySelector('.dr-size').onchange=e=>{ const v=parseFloat(e.target.value); if(!isNaN(v)){ r.size=v; save(); } };
    row.querySelector('.dr-label').onchange=e=>{ r.label=e.target.value; save(); };
    row.querySelector('.dr-nav').onchange=e=>{ r.navigable=e.target.checked; save(); };
  });
}
$('#ruleSearch').oninput=renderDrules;
$('#drAdd').onclick=()=>{
  const term=mechanics[activeTab]?.[0];
  $('#ruleSearch').value='';
  drules.unshift({enabled:false,name:term||'New rule',categories:[],match:term?[term]:[],shape:'Circle',color:'#ffd926',opacity:1,size:4,_open:true});
  renderDrules(); saveDrules();
  $('#drList .dr-name')?.focus();
};
/* ── Add-rule picker: browse the area's live ENTITIES + terrain TILE names + monster MODS, filter,
   click to seed a rule (entity → entity rule by category; tile → Tile rule; mod → Monster rule whose
   Mods matcher targets that affix id). Removes the guesswork of typing metadata/mod ids. ── */
let _pickEl=null, _pickEnts=[], _pickTiles=[], _pickKind='all', _pickQ='';
const lastSeg=s=>((s||'').split('/').pop()||'').replace(/@\d+$/,'').replace(/\.tdt$/i,'');
function ensurePick(){
  if(_pickEl) return _pickEl;
  _pickEl=document.createElement('dialog'); _pickEl.id='pickPop';
  _pickEl.innerHTML=`<div class="pickbox">
    <div class="pickhead">
      <input id="pickSearch" type="search" placeholder="filter by name / metadata / tile path / mod id…">
      <span class="pickkinds"><button class="chip on" data-k="all">All</button><button class="chip" data-k="entity">Entities</button><button class="chip" data-k="tile">Tiles</button><button class="chip" data-k="mod">Mods</button></span>
      <button class="pickclose" title="close">✕</button>
    </div>
    <div class="picklist" id="pickList"></div>
    <div class="pickfoot">Click a target to add a rule for it (opens expanded to refine). Entities seed an entity rule; tiles seed a Tile rule; mods seed a Monster rule matching that affix.</div>
  </div>`;
  document.body.appendChild(_pickEl);
  _pickEl.querySelector('.pickclose').onclick=()=>_pickEl.close();
  _pickEl.onclick=e=>{ if(e.target===_pickEl) _pickEl.close(); };
  _pickEl.querySelector('#pickSearch').oninput=e=>{ _pickQ=e.target.value.toLowerCase(); renderPick(); };
  _pickEl.querySelectorAll('.pickkinds .chip').forEach(c=>c.onclick=()=>{ _pickKind=c.dataset.k; _pickEl.querySelectorAll('.pickkinds .chip').forEach(x=>x.classList.toggle('on',x===c)); renderPick(); });
  return _pickEl;
}
async function openPicker(){
  const pop=ensurePick(); pop.showModal();
  _pickQ=''; _pickKind='all';
  pop.querySelector('#pickSearch').value=''; pop.querySelectorAll('.pickkinds .chip').forEach((x,j)=>x.classList.toggle('on',j===0));
  $('#pickList').innerHTML='<div class="pickempty">Loading…</div>';
  try{ _pickEnts=await getJSON('/entities?limit=1000')||[]; }catch(_){ _pickEnts=[]; }
  try{ const t=await getJSON('/api/tiles'); _pickTiles=(t&&t.tiles)||[]; }catch(_){ _pickTiles=[]; }
  renderPick(); pop.querySelector('#pickSearch').focus();
}
/* Aggregate the live entities' affix-mod ids into distinct rows: one per mod id, with a carrier
   count and a few example monster names — so you can see which auras/buffs are actually in the zone
   right now and pick one to track. (Each entity lists a mod id at most once, so count = #monsters.) */
function pickMods(){
  const map=new Map(); // modId -> {count, names:Set}
  _pickEnts.forEach(e=>{ (e.mods||[]).forEach(m=>{ if(!m)return; let v=map.get(m); if(!v){v={count:0,names:new Set()}; map.set(m,v);} v.count++; const nm=e.name||lastSeg(e.metadata); if(nm) v.names.add(nm); }); });
  return [...map.entries()].sort((a,b)=>b[1].count-a[1].count).map(([m,v])=>({
    kind:'mod', cat:'Mod', name:m, modId:m, count:v.count,
    sub:[...v.names].slice(0,4).join(', ')||'monster affix',
  }));
}
function pickItems(){
  const q=_pickQ, out=[];
  if(_pickKind==='all'||_pickKind==='entity'){
    const seen=new Set();
    _pickEnts.forEach(e=>{ const k=e.category+'|'+e.metadata; if(seen.has(k))return; seen.add(k);
      if(q && !((e.metadata||'').toLowerCase().includes(q)||(e.name||'').toLowerCase().includes(q)||(e.category||'').toLowerCase().includes(q)))return;
      out.push({kind:'entity',cat:e.category,name:e.name||lastSeg(e.metadata),sub:e.metadata,rarity:e.rarity}); });
  }
  if(_pickKind==='all'||_pickKind==='tile'){
    _pickTiles.forEach(p=>{ if(q && !p.toLowerCase().includes(q))return; out.push({kind:'tile',cat:'Tile',name:lastSeg(p),sub:p}); });
  }
  if(_pickKind==='all'||_pickKind==='mod'){
    pickMods().forEach(it=>{ if(q && !(it.name.toLowerCase().includes(q)||it.sub.toLowerCase().includes(q)))return; out.push(it); });
  }
  return out;
}
function renderPick(){
  const items=pickItems(), list=$('#pickList');
  list.innerHTML = items.length ? items.slice(0,600).map((it,i)=>
    `<button class="pickrow" data-i="${i}"><span class="pickbadge ${it.kind}">${it.kind==='tile'?'TILE':it.kind==='mod'?'MOD':esc(it.cat)}</span>`
    +`<span class="picknm">${esc(it.name)}</span><span class="picksub">${esc(it.sub)}</span>`
    +(it.kind==='mod'?`<span class="pickcount">×${it.count}</span>`:'')
    +(it.rarity&&it.rarity!=='NonMonster'?`<span class="pickrar">${esc(it.rarity)}</span>`:'')+`</button>`).join('')
    : `<div class="pickempty">No matches${(_pickEnts.length+_pickTiles.length===0)?' — are you in game?':''}.</div>`;
  $$('#pickList .pickrow').forEach(row=>row.onclick=()=>pickItem(items[+row.dataset.i]));
}
function pickItem(it){
  if(!it) return;
  let r;
  if(it.kind==='tile')
    r={enabled:true,name:it.name,categories:['Tile'],match:[lastSeg(it.sub)],shape:'Diamond',color:'#f259f2',opacity:1,size:5,navigable:true,_open:true};
  else if(it.kind==='mod')
    r={enabled:true,name:it.name,categories:['Monster'],match:[],mods:[it.modId],shape:'Star',color:'#26d9c0',opacity:1,size:6,_open:true};
  else
    r={enabled:true,name:it.name,categories:[it.cat],match:[lastSeg(it.sub)],shape:'Star',color:'#ffd926',opacity:1,size:6,_open:true};

  $('#ruleSearch').value='';
  drules.unshift(r); renderDrules(); saveDrules();
  _pickEl.close();
  const first=$('#drList .drrow'); if(first) first.scrollIntoView({block:'center'});
}
$('#drPick')?.addEventListener('click',openPicker);
function renderHidden(){
  $('#hideList').innerHTML = hidden.length ? hidden.map(p=>
    `<span class="chip on" data-p="${esc(p)}">${esc(p)} <button class="achipx" aria-label="Remove ${esc(p)}">&#10005;</button></span>`).join('')
    : '<span style="color:var(--ink-faint);font-size:11px;font-style:italic">Nothing hidden.</span>';
  $$('#hideList .chip').forEach(c=>c.querySelector('button').onclick=()=>{ postHidden({remove:c.dataset.p}).then(loadFilters); });
}
$('#hideAdd').onclick=()=>{
  const p=$('#hidePattern').value.trim(); if(!p) return;
  $('#hidePattern').value='';
  postHidden({add:p}).then(loadFilters);
};
$('#hidePattern').onkeydown=e=>{ if(e.key==='Enter') $('#hideAdd').click(); };

/* ── Landmarks tab: view/edit the curated map-label table (baked + user overlay) + import/export ── */
let lmEntries=[], lmAreaOnly=true, lmQ='';
async function loadLandmarks(){
  try{ const r=await getJSON('/api/landmarks'); lmEntries=r.entries||[]; }catch(e){ lmEntries=[]; }
  const a=$('#lmArea'); if(a && !a.value) a.value=(state&&state.areaCode)||'';
  renderLandmarks();
}
async function postLandmarks(body){
  try{ const r=await fetch('/api/landmarks',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}); const j=await r.json(); if(j&&j.entries) lmEntries=j.entries; notifySave(r.ok); }catch(e){notifySave(false);}
  renderLandmarks();
}
function lmRow(e){
  const badge=e.suppressed?'hidden':e.source;
  const del=e.suppressed?'Restore':(e.source==='user'?'Remove':'Hide');
  return `<div class="lmrow${e.suppressed?' sup':''}" data-area="${esc(e.area)}" data-pat="${esc(e.pattern)}">
    <span class="lmbadge ${badge}">${badge}</span>
    <span class="lmarea">${esc(e.area)}</span>
    <input class="mname lmlabel" value="${esc(e.label||'')}" placeholder="${e.suppressed?'(hidden)':'label'}">
    <span class="lmpath" title="${esc(e.pattern)}">${esc(e.pattern)}</span>
    <button class="delbtn lm-del">${del}</button>
  </div>`;
}
function renderLandmarks(){
  const host=$('#lmList'); if(!host) return;
  const area=(state&&state.areaCode)||'';
  const rows=lmEntries.filter(e=>{
    if(lmAreaOnly && e.area!=='*' && e.area!==area) return false;
    if(lmQ){ if(!((e.area+' '+e.pattern+' '+(e.label||'')).toLowerCase().includes(lmQ))) return false; }
    return true;
  });
  host.innerHTML = rows.length ? rows.map(lmRow).join('')
    : `<p class="hint-row">No curated landmarks${lmAreaOnly?' for this area ('+esc(area||'—')+')':''}. Add one below${lmAreaOnly?', or turn off &ldquo;This area only&rdquo;':''}.</p>`;
  $$('#lmList .lmrow').forEach(row=>{
    const area=row.dataset.area, pat=row.dataset.pat, e=lmEntries.find(x=>x.area===area&&x.pattern===pat); if(!e) return;
    row.querySelector('.lmlabel').onchange=ev=>postLandmarks({set:{area,pattern:pat,label:ev.target.value}});
    row.querySelector('.lm-del').onclick=()=>{
      if(e.suppressed || e.source==='user') postLandmarks({remove:{area,pattern:pat}}); // restore baked / delete user
      else postLandmarks({set:{area,pattern:pat,label:null}});                          // suppress a baked entry
    };
  });
}
$('#lmSearch')?.addEventListener('input',e=>{ lmQ=e.target.value.toLowerCase(); renderLandmarks(); });
$('#lmAreaOnly')?.addEventListener('click',()=>{ lmAreaOnly=!lmAreaOnly; $('#lmAreaOnly').classList.toggle('on',lmAreaOnly); renderLandmarks(); });
$('#lmAdd')?.addEventListener('click',()=>{
  const area=($('#lmArea').value||'').trim(), pat=($('#lmPat').value||'').trim(), label=($('#lmLabel').value||'').trim();
  if(!area||!pat||!label) return;
  $('#lmPat').value=''; $('#lmLabel').value='';
  postLandmarks({set:{area,pattern:pat,label}});
});
$('#lmExport')?.addEventListener('click',async()=>{
  try{ const txt=await (await fetch('/api/landmarks?export=1',{cache:'no-store'})).text();
    const a=document.createElement('a'); a.href=URL.createObjectURL(new Blob([txt],{type:'application/json'}));
    a.download='CustomLandmarks.json'; a.click(); URL.revokeObjectURL(a.href);
  }catch(e){}
});
$('#lmImport')?.addEventListener('click',()=>{
  const inp=document.createElement('input'); inp.type='file'; inp.accept='.json,application/json';
  inp.onchange=()=>{ const f=inp.files&&inp.files[0]; if(!f) return; const rd=new FileReader();
    rd.onload=()=>{ try{ postLandmarks({import:JSON.parse(rd.result)}); }catch(_){ alert('Invalid JSON file'); } };
    rd.readAsText(f); };
  inp.click();
});

/* ── atlas tab (read-only inspection of the map-data we can read) ── */
const findMap=$('#atlasFind'), mapStatus=$('#atlasFindStatus'), mapMatches=$('#atlasMatches');
let mapRevision=-1, mapEdit=0, mapPending=false, mapTimer, mapWrites=Promise.resolve();
async function pollAtlasSearch(){
  if(mapPending) return;
  const edit=mapEdit, after=mapRevision;
  try{
    const d=await getJSON('/api/atlas?search=1&after='+after);
    if(edit!==mapEdit||after!==mapRevision) return;
    if(d.pending){ clearTimeout(mapTimer); mapTimer=setTimeout(pollAtlasSearch,160); return; }
    if(d.revision===undefined) return;
    mapRevision=d.revision;
    if(findMap.value!==d.query) findMap.value=d.query;
    const rows=d.rows||[];
    mapStatus.textContent=!d.open?'Open the Atlas in-game to read maps.':!d.ready?'Reading map names…':
      !d.query?'The nearest match gets a light blue route. Click a result to pin it.':
      rows.length?rows.length+(rows.length===1?' match':' matches')+' · Click to pin a map.':'No unfinished maps match.';
    mapMatches.innerHTML=rows.map(m=>{
      const active=m.gridX===d.gridX&&m.gridY===d.gridY;
      const details=[...m.tags,m.city].filter(Boolean).join(' · ');
      const distance=m.hops==null?'Unreachable':m.hops+(m.hops===1?' map':' maps');
      return '<button aria-pressed="'+active+'" data-x="'+m.gridX+'" data-y="'+m.gridY+'"><span>'+esc(m.name)
        +'<small>'+esc(details)+'</small></span><b>'+distance+'</b></button>';
    }).join('');
  }catch(e){
    if(edit===mapEdit){ mapRevision=-1; mapStatus.textContent='Could not read the Atlas. Retrying…'; }
  }
}
function setAtlasSearch(button){
  const edit=++mapEdit, input={query:findMap.value};
  if(button){ input.gridX=+button.dataset.x; input.gridY=+button.dataset.y; }
  else { mapMatches.replaceChildren(); mapMatches.scrollTop=0; }
  clearTimeout(mapTimer);
  mapPending=true;
  mapStatus.textContent=input.query?'Searching…':'';
  // Serialize writes so a slow request cannot reinstate an earlier query after Clear.
  mapTimer=setTimeout(()=>{
    mapWrites=mapWrites.then(async()=>{
      if(edit!==mapEdit) return;
      try{
        const r=await fetch('/api/atlas-search',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(input)});
        if(!r.ok) throw 0;
        if(edit===mapEdit){ mapPending=false; mapTimer=setTimeout(pollAtlasSearch,220); }
      }catch(e){
        if(edit===mapEdit){ mapPending=false; mapStatus.textContent='Search failed. Try again.'; }
      }
    });
  },button||!input.query?0:120);
}
findMap.oninput=()=>setAtlasSearch();
$('#atlasFindClear').onclick=()=>{ findMap.value=''; setAtlasSearch(); findMap.focus(); };
findMap.onkeydown=e=>{ if(e.key==='Escape'){ e.preventDefault(); $('#atlasFindClear').click(); } };
mapMatches.onclick=e=>{ const button=e.target.closest('button'); if(button) setAtlasSearch(button); };

async function pollCrux(){
  const status=$('#cruxStatus'), list=$('#cruxStops');
  if(!$('[data-set="atlasCruxGrinder"]').checked){ status.textContent=''; list.replaceChildren(); return; }
  try{
    const d=await getJSON('/api/crux-plan'), stops=d.stops||[];
    const maps=n=>n+(n===1?' map':' maps');
    const best=stops.filter(s=>s.group===1);
    status.textContent=!stops.length?(d.open?'No reachable Crux on this Atlas.':'Open the Atlas in-game to plan the route.'):
      'Best now: '+best.length+' Crux in '+maps(best.at(-1).total)+' · All '+stops.length+' in '+maps(stops.at(-1).total)
      +(d.unreachable?' · '+d.unreachable+' not reachable yet':'')+(d.open?'':' · Open the Atlas to update');
    list.innerHTML=stops.map((s,i)=>'<div class="row"><div class="rl">'+s.order+'. Crux'
      +(s.group===1?' <span class="tag">Best</span>':stops[i-1].group===s.group?' <span class="tag">Connected to '+(s.order-1)+'</span>':'')
      +'<small>'+(s.maps.length?esc(s.maps.join(' → ')):'Ready. No map needed.')+'</small></div><b>'+(s.maps.length?maps(s.maps.length):'Ready')+'</b></div>').join('');
  }catch(e){ status.textContent='Could not read the plan. Retrying…'; }
}

let atlasOptsWired=false, atlasGroupsData=[];
async function wireAtlasOpts(){
  let s; try{ s=await getJSON('/api/settings'); }catch(e){ return; }
  document.querySelectorAll('#atlasOpts [data-atset]').forEach(el=>{
    const k=el.dataset.atset;
    if(el.type==='checkbox'){ el.checked=!!s[k]; el.onchange=()=>saveSetting(k,el.checked); }
    else { el.value=s[k]; el.onchange=()=>saveSetting(k, parseFloat(el.value)); }
  });
  const mode=$('#atlasArrowMode');
  mode.value=['off','highlights'].includes(s.atlasArrowMode)?s.atlasArrowMode:'custom';
  mode.disabled=false;
  mode.onchange=()=>{
    if(atlasData) renderAtlasHighlight(atlasData);
    saveSetting('atlasArrowMode',mode.value);
  };
  atlasOptsWired=true;
  atlasGroupsData = Array.isArray(s.atlasGroups) ? s.atlasGroups.map(g=>({name:g.name||'',color:g.color||'#E0B341',maps:(g.maps||[]).slice()})) : [];
  renderAtlasGroups();
}
function saveAtlasGroups(){ saveSetting('atlasGroups', atlasGroupsData); }
function renderAtlasGroups(){
  const box=document.querySelector('#atlasGroups'); if(!box) return;
  if(atlasGroupsData.length===0){ box.innerHTML='<span class="hint-row">No groups. Maps in a group draw in its colour when tracked.</span>'; return; }
  box.innerHTML = atlasGroupsData.map((g,i)=>
    '<div class="atlasGroup">'
    +'<input data-group-index="'+i+'" data-gf="name" value="'+esc(g.name)+'" placeholder="group name" style="width:100%">'
    +'<input data-group-index="'+i+'" aria-label="Group color" data-gf="color" type="color" value="'+esc(g.color)+'" style="width:40px;height:28px;padding:0;border:none;background:none">'
    +'<textarea data-group-index="'+i+'" data-gf="maps" rows="2" placeholder="one map name per line" style="width:100%;resize:vertical">'+esc((g.maps||[]).join('\n'))+'</textarea>'
    +'<button class="chip" data-gdel="'+i+'">Delete</button></div>'
  ).join('');
  box.querySelectorAll('[data-gf]').forEach(el=>{
    const i=+el.dataset.groupIndex, f=el.dataset.gf;
    el.onchange=()=>{ if(f==='maps') atlasGroupsData[i].maps=el.value.split('\n').map(x=>x.trim()).filter(Boolean); else atlasGroupsData[i][f]=el.value; saveAtlasGroups(); };
  });
  box.querySelectorAll('[data-gdel]').forEach(b=>b.onclick=()=>{ atlasGroupsData.splice(+b.dataset.gdel,1); renderAtlasGroups(); saveAtlasGroups(); });
}
document.querySelector('#atlasGroupAdd')?.addEventListener('click',()=>{ atlasGroupsData.push({name:'New group',color:'#E0B341',maps:[]}); renderAtlasGroups(); saveAtlasGroups(); });
async function loadAtlas(){
  $('#atlasStatus').textContent='reading…';
  if(!atlasOptsWired) await wireAtlasOpts();
  if(!atlasOptsWired){ $('#atlasStatus').textContent='Settings unavailable. Refresh to retry.'; return; }
  try{ atlasData=await getJSON('/api/atlas'); }catch(e){ $('#atlasStatus').textContent='Request failed. Refresh to retry.'; return; }
  renderAtlas();
}
function renderAtlas(){
  const d=atlasData; if(!d){ return; }
  const st=$('#atlasStatus'); const nd=d.nodes;
  if(!(nd&&nd.total)) st.textContent = d.note || 'atlas closed — open it in-game + Refresh';
  else if(nd.resolved===false) st.textContent='Reading map names. Refresh in a moment.';
  else st.textContent = nd.total+' nodes · '+nd.hasContent+' with content · '
        +(d.allKinds?.length||0)+' kind / '+(d.allTags?.length||0)+' content / '+(d.allMaps?.length||0)+' map filters';
  // Seed active rules from the overlay (once): tracked + arrow sets. Then render the filter table.
  if(atlasHl===null){ atlasHl=new Set((d.highlightTags||[]).map(t=>t.toLowerCase())); atlasNav=new Set((d.navTags||[]).map(t=>t.toLowerCase())); atlasArrow=new Set((d.arrowTags||[]).map(t=>t.toLowerCase())); }
  renderAtlasHighlight(d);
}
// Atlas filter categories and matching ring colours.
function catContent(t){ const s=t.toLowerCase(); if(/not shown|\[dnt\]/.test(s))return'Hidden'; if(/boss/.test(s))return'Boss'; if(/influence/.test(s))return'Influence'; return'Mechanic'; }
function catMap(t){ const s=t.toLowerCase(); if(/citadel/.test(s))return'Citadel'; if(/tower/.test(s))return'Tower'; if(/temple/.test(s))return'Temple'; if(/vaal/.test(s))return'Vaal'; return'Map'; }
// Per-category colour (badge tint).
const CATCOL={City:'#e9ad67',Boss:'#e0533a',Mechanic:'#3ca0ff',Influence:'#a06cff',Hidden:'#ff5db1',Citadel:'#e0b341',Castle:'#ef8752','Usable Outpost':'#3dd68c','Player Hideout':'#ffd24d',Crux:'#9fb4ff','Crux ready':'#ff4fd8',Tower:'#2fb6a8',Temple:'#d98a2b',Vaal:'#c0395a',Unique:'#c678dd',Merchant:'#5aa9e6',Map:'#8a93a0',Type:'#d98a2b'};
function catBadge(cat){ const c=CATCOL[cat]||'#8a93a0'; return '<span style="padding-left:6px;border-left:3px solid '+c+';font-size:12px;color:var(--ink-dim)">'+esc(cat)+'</span>'; }
// Build the unified filter list (content + map) with {title,count,cat,group}.
function atlasFilterRows(d){
  const rows=[];
  (d.allCities||[]).forEach(t=>rows.push({title:t.tag,count:t.count,remaining:t.remaining,group:'Cities',cat:'City'}));
  // Kind rows first: tracking one (e.g. "Tower") rings + routes to EVERY map of that archetype.
  (d.allKinds||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Kind',cat:t.tag}));
  // Type rows (#7): maps.json type/tags — unique / lineage / arbiter. One-click route-to-all-of-a-kind.
  (d.allDataTags||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Type',cat:'Type'}));
  (d.allTags||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Content',cat:catContent(t.tag),desc:t.desc}));
  (d.allMaps||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Map',cat:catMap(t.tag)}));
  return rows;
}
let atlasHlSort={key:'count',dir:-1};
function renderAtlasHighlight(d){
  const box=$('#atlasHlTable'); if(!box) return;
  const mode=$('#atlasArrowMode').value;
  const arrows=mode==='custom'?atlasArrow:mode==='highlights'?atlasHl:new Set();
  $('#atlasArrowClear').hidden=mode!=='custom'||!arrows.size;
  $('#atlasArrowHint').textContent=mode==='custom'?'Choose targets in the Arrow column.':
    mode==='highlights'?'Only highlighted targets get arrows.':'Your custom arrows are saved.';
  $('#atlasHlClear').textContent=mode==='custom'?'Clear all':'Clear highlights and routes';
  updateHlCount(arrows);
  let rows=atlasFilterRows(d);
  if(rows.length===0){ box.innerHTML='<span class="hint-row" style="padding:8px;display:block">No filters yet (open the Atlas + Refresh).</span>'; return; }
  if(atlasGroup!=='all') rows=rows.filter(r=>r.group===atlasGroup);
  const flt=($('#atlasHlFilter')?.value||'').trim().toLowerCase();
  if(flt) rows=rows.filter(r=>r.title.toLowerCase().includes(flt)||r.cat.toLowerCase().includes(flt)||r.group.toLowerCase().includes(flt)
    ||(r.group==='Cities' && ('4 tablets 4 tablet slots biome'.includes(flt)||flt==='citys')));
  if(atlasHlSelOnly) rows=rows.filter(r=>{const k=r.title.toLowerCase(); return atlasHl.has(k)||atlasNav.has(k)||arrows.has(k);});
  $('#cityHint').hidden=!rows.some(r=>r.group==='Cities') || (atlasGroup==='all'&&!flt);
  const k=atlasHlSort.key, dir=atlasHlSort.dir;
  rows.sort((a,b)=>{
    const ak=a.title.toLowerCase(), bk=b.title.toLowerCase();
    let v;
    if(k==='count') v=a.count-b.count;
    else if(k==='trk') v=(atlasHl.has(ak)?1:0)-(atlasHl.has(bk)?1:0);
    else if(k==='nav') v=(atlasNav.has(ak)?1:0)-(atlasNav.has(bk)?1:0);
    else if(k==='arw') v=(arrows.has(ak)?1:0)-(arrows.has(bk)?1:0);
    else v=(''+a[k]).localeCompare(''+b[k]);
    return v*dir || a.title.localeCompare(b.title);
  });
  if(!rows.length){box.innerHTML='<div class="empty">No matching filters</div>';return;}
  const sa=key=> atlasHlSort.key===key ? (atlasHlSort.dir<0?' ▼':' ▲') : '';
  let html='<div class="atlasRule" style="position:sticky;top:0;z-index:1;background:var(--panel);border-bottom:1px solid var(--line);font-weight:600;font-size:11px">'
    +'<button data-sort="trk" title="Ring matching maps">Highlight'+sa('trk')+'</button>'
    +'<button data-sort="nav" title="Draw routes">Route'+sa('nav')+'</button>'
    +'<button data-sort="arw" title="Point to off-screen maps">Arrow'+sa('arw')+'</button>'
    +'<button data-sort="title" style="cursor:pointer">Title'+sa('title')+'</button>'
    +'<button data-sort="count" style="cursor:pointer;text-align:right">Count'+sa('count')+'</button>'
    +'<button data-sort="cat" style="cursor:pointer">Category'+sa('cat')+'</button></div>';
  html+=rows.map(r=>{
    const key=r.title.toLowerCase(); const trk=atlasHl.has(key), nav=atlasNav.has(key), arw=arrows.has(key);
    const count=r.group!=='Cities'?r.count:!d.nodes?.total||d.nodes.resolved===false?'&mdash;':r.remaining+'/'+r.count;
    const toggle=(name,on,cls,disabled=false)=>'<input type="checkbox" class="'+cls+'" aria-label="'+name+' '+esc(r.title)+'" title="'+(disabled?'Switch to Custom to edit arrows':name)+'"'+(on?' checked':'')+(disabled?' disabled':'')+'>';
    return '<div class="hlrow atlasRule" data-tag="'+esc(r.title)+'" style="cursor:pointer;border-bottom:1px solid var(--line)'+((trk||nav||arw)?';background:var(--selected)':'')+'">'
      +toggle('Highlight',trk,'hltrk')+toggle('Route',nav,'hlnav')+toggle('Arrow',arw,'hlarw',mode!=='custom')
      +'<span title="'+esc(r.desc||r.title)+'">'+esc(r.title)+'</span>'
      +'<span class="amono" style="text-align:right"'+(r.remaining==null?'':' title="Unfinished / total"')+'>'+count+'</span>'
      +'<span>'+catBadge(r.cat)+'</span></div>';
  }).join('');
  box.innerHTML=html;
  $$('#atlasHlTable [data-sort]').forEach(h=>h.onclick=()=>{ const key=h.dataset.sort; if(atlasHlSort.key===key) atlasHlSort.dir*=-1; else atlasHlSort={key,dir:(key==='count'||key==='trk'||key==='nav'||key==='arw')?-1:1}; renderAtlasHighlight(d); });
  $$('#atlasHlTable .hlrow[data-tag]').forEach(row=>row.onclick=e=>{
    const key=row.dataset.tag.toLowerCase();
    const set=e.target.matches('.hlarw')?atlasArrow:e.target.matches('.hlnav')?atlasNav:atlasHl;
    if(set.has(key)) set.delete(key); else set.add(key);
    renderAtlasHighlight(d); postAtlasHighlight();
  });
}
// Show only effective rules. The saved custom list stays separate when arrows follow highlights.
function updateHlCount(arrows){
  const box=$('#atlasActive'); if(!box) return;
  const keys=new Set([...atlasHl,...atlasNav,...arrows]);
  if(keys.size===0){ box.innerHTML='<span class="hint-row">No active rules &mdash; click a row or a Quick set.</span>'; return; }
  // Recover original-case titles from the data.
  const titleOf={}; (atlasData?atlasFilterRows(atlasData):[]).forEach(r=>titleOf[r.title.toLowerCase()]=r.title);
  const chip=k=>{ const t=titleOf[k]||k; const marks=(atlasHl.has(k)?'<span title="Highlight">&#9745;</span>':'')+(atlasNav.has(k)?'<span style="color:#3ddc97" title="Nav">&#8674;</span>':'')+(arrows.has(k)?'<span style="color:#e0b341" title="Arrow">&#10148;</span>':'');
    return '<span class="achip">'+marks+'<b>'+esc(t)+'</b><button class="achipx" data-k="'+esc(k)+'" aria-label="Remove '+esc(t)+'">&times;</button></span>'; };
  box.innerHTML=[...keys].sort().map(chip).join('');
  $$('#atlasActive .achipx').forEach(x=>x.onclick=()=>{ const k=x.dataset.k; atlasHl.delete(k); atlasNav.delete(k); if(arrows===atlasArrow) atlasArrow.delete(k); renderAtlasHighlight(atlasData); postAtlasHighlight(); });
}
// Push the active rules (original-case) to the overlay.
async function postAtlasHighlight(){
  // Build {tag,color,track,nav,arrow} rules: colour = the row's category colour, so in-game rings match the table.
  const rows=atlasData?atlasFilterRows(atlasData):[];
  const rules=rows.filter(r=>{const k=r.title.toLowerCase(); return atlasHl.has(k)||atlasNav.has(k)||atlasArrow.has(k);})
    .map(r=>{const k=r.title.toLowerCase(); return {tag:r.title, color:(CATCOL[r.cat]||'#3ca0ff'), track:atlasHl.has(k), nav:atlasNav.has(k), arrow:atlasArrow.has(k)};});
  // Retain saved targets absent from this character's current atlas.
  const posted=new Set(rules.map(r=>r.tag.toLowerCase()));
  for(const k of new Set([...atlasHl,...atlasNav,...atlasArrow])){
    if(!posted.has(k)) rules.push({tag:k,track:atlasHl.has(k),nav:atlasNav.has(k),arrow:atlasArrow.has(k)});
  }
  try{ await fetch('/api/atlas-highlight',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({rules})}); }catch(e){}
}
$('#atlasArrowClear').onclick=()=>{ atlasArrow.clear(); renderAtlasHighlight(atlasData); postAtlasHighlight(); };
$('#atlasHlClear').onclick=()=>{
  if(!atlasData) return;
  atlasHl.clear(); atlasNav.clear();
  if($('#atlasArrowMode').value==='custom') atlasArrow.clear();
  renderAtlasHighlight(atlasData); postAtlasHighlight();
};
$('#atlasHlFilter')?.addEventListener('input',()=>{ if(atlasData) renderAtlasHighlight(atlasData); });
$('#atlasHlSelOnly')?.addEventListener('click',e=>{ atlasHlSelOnly=!atlasHlSelOnly; e.target.classList.toggle('on',atlasHlSelOnly); if(atlasData) renderAtlasHighlight(atlasData); });
$('#atlasHelp')?.addEventListener('click',()=>{ const b=$('#atlasHelpBox'); if(b) b.hidden=!b.hidden; });
// Group filter chips (All / Kind / Content / Map).
$$('[data-group]').forEach(b=>b.addEventListener('click',()=>{ atlasGroup=b.dataset.group; $$('[data-group]').forEach(x=>x.classList.toggle('on',x===b)); if(atlasData) renderAtlasHighlight(atlasData); }));
// Quick presets: select matching rows and flip the relevant toggles in one click.
const ATLAS_PRESETS={
  castles: {m:r=>r.group==='Kind'&&r.title==='Castle', trk:1,nav:1,arw:1},
  outposts:{m:r=>r.group==='Kind'&&r.title==='Usable Outpost', trk:1,nav:0,arw:0},
  crux:    {m:r=>r.group==='Kind'&&r.cat.startsWith('Crux'),   trk:1,nav:1,arw:1},
  citadels:{m:r=>r.cat==='Citadel'||/citadel/i.test(r.title), trk:1,nav:1,arw:1},
  deadly:  {m:r=>/deadly/i.test(r.title),                     trk:1,nav:1,arw:0},
  bosses:  {m:r=>/boss/i.test(r.title),                       trk:1,nav:0,arw:0},
  towers:  {m:r=>r.cat==='Tower'||/tower/i.test(r.title),     trk:1,nav:1,arw:0},
  uniques: {m:r=>r.cat==='Unique'||/unique/i.test(r.title),   trk:1,nav:1,arw:0},
};
$$('#atlasPresets [data-preset]').forEach(b=>b.addEventListener('click',()=>{
  const p=ATLAS_PRESETS[b.dataset.preset]; if(!p||!atlasData) return;
  atlasFilterRows(atlasData).filter(p.m).forEach(r=>{ const k=r.title.toLowerCase(); if(p.trk)atlasHl.add(k); if(p.nav)atlasNav.add(k); if(p.arw && $('#atlasArrowMode').value==='custom')atlasArrow.add(k); });
  renderAtlasHighlight(atlasData); postAtlasHighlight();
}));

$('#atlasRefresh')?.addEventListener('click',loadAtlas);
/* ── map/session grind tracker (Session drawer, GET /api/grind) ── */
function fmtDur(ms){
  const s=Math.max(0, Math.floor((ms||0)/1000));
  const h=Math.floor(s/3600), m=Math.floor((s%3600)/60), sec=s%60;
  return h ? h+':'+String(m).padStart(2,'0')+':'+String(sec).padStart(2,'0') : m+':'+String(sec).padStart(2,'0');
}
let grindRequest=0;
async function pollGrind(){
  const request=++grindRequest;
  try{
    const next=await getJSON('/api/grind');
    if(request===grindRequest){ grind=next; renderGrind(); }
  }catch{}
}
function renderGrindCfg(){
  const fields={time:'Map time',collected:'Collected',session:'Session',rate:'Session / h',ground:'Ground seen',kills:'Kills',normal:'Normal',magic:'Magic',rare:'Rare',unique:'Unique'};
  const selected=grindCfg.fields||['time','collected','rate','kills','ground'];
  $('#grindFields').innerHTML=Object.entries(fields).map(([key,title])=>'<label><input type="checkbox" value="'+key+'"'+(selected.includes(key)?' checked':'')+'>'+title+'</label>').join('');
  $('#grindPosition').value=grindCfg.position||'BottomLeft';
  $('#grindUnit').value=grindCfg.unit||'Auto';
  $('#grindCurrencies').value=(grindCfg.currencies||[]).join(', ');
  const t=$('#grindToggle'); if(t && grindCfg) t.checked=!!grindCfg.enabled;
  const h=$('#grindHudToggle'); if(h && grindCfg) h.checked=grindCfg.showHud!==false;
}
function renderGrind(){
  const sum=$('#grindSummary'), mapsEl=$('#grindMaps'), topEl=$('#grindTop');
  if(!sum || !mapsEl || !topEl) return;
  const g=grind;
  if(!g || typeof g.overallMs!=='number'){
    sum.innerHTML=''; mapsEl.hidden=true; topEl.hidden=true;
    return;
  }
  const kv=(l,v)=>'<div class="kv"><span>'+esc(l)+'</span><span>'+v+'</span></div>';
  const val=(ex,color)=>'<span style="color:'+esc(color||'var(--ink)')+'">'+esc(ex||'')+'</span>';
  const mapLabel=m=>m?esc(m.name)+' <span style="opacity:.65">'+esc(m.code)+' · lvl '+esc(String(m.level))+' · '+val(m.value,m.color)+'</span>':'—';
  const ex=n=>Number(n).toLocaleString(undefined,{maximumFractionDigits:4})+'ex';
  const farm=f=>f?.sampled?ex(f.collectedEx)+(f.unpriced?' · '+Number(f.unpriced)+' unpriced':''):'Bag unavailable';
  const stats=(a,period)=>a ? kv('Collected',farm({...a,sampled:a.sampledMaps>0}))
    +kv('Maps with bag data',Number(a.sampledMaps)+' / '+Number(a.maps))
    +kv('Collected / map',a.sampledMaps?ex(a.perMap):'—')
    +kv('Collected / h · '+period,a.sampledMaps?ex(a.perHour):'—')
    +kv('Kills',String(Number(a.kills)))
    +kv('Best collected',a.bestName?esc(a.bestName)+' · '+ex(a.bestEx):'—') : '';
  const kills=k=>k?Number(k.total)+' kills · N '+Number(k.normal)+' / M '+Number(k.magic)+' / R '+Number(k.rare)+' / U '+Number(k.unique):'';
  let s=stats(g.session,'overall');
  s+=kv('Maps visited', esc(String(g.visitedMaps||0)));
  if(g.active) s+=kv('Current map', esc(g.active.name)+' <span style="color:'+esc(g.active.color||'var(--accent)')+'">'+esc(fmtDur(g.active.durationMs))+'</span>');
  if(g.active && !g.active.bagReady) s+=kv('Backpack','Waiting for a complete read');
  s+=kv('Map time', esc(fmtDur(g.mapMs)));
  s+=kv('Town / hideout', esc(fmtDur(g.townHideoutMs)));
  s+=kv('Overall', esc(fmtDur(g.overallMs)));
  s+=kv(g.totalLabel||'Priced ground loot seen', val(g.totalLoot||'—', g.totalLootColor));
  s+=kv('Ground / h · maps', esc(g.exPerHourMapText||'—'));
  s+=kv('Ground / h · overall', esc(g.exPerHourOverallText||'—'));
  s+=kv('Last ground seen', mapLabel(g.lastMap));
  s+=kv('Best ground seen', mapLabel(g.bestMap));
  sum.innerHTML=s;

  const history=$('#grindHistory');
  const rank=$('#grindOrder').value==='value';
  const order=rows=>rank ? rows.sort((a,b)=>Number(b.farm.sampled)-Number(a.farm.sampled)||b.farm.collectedEx-a.farm.collectedEx) : rows;
  const saved=rank+JSON.stringify(g.history||[]);
  if(history.lastSaved!==saved){
    history.lastSaved=saved;
    history.hidden=!g.history?.length;
    history.innerHTML=order([...(g.history||[])]).map(m=>'<div class="grindrow"><div class="gn">'+esc(m.name)+'</div><div class="gm">'+esc(new Date(m.startedUtc).toLocaleString())+' · '+fmtDur(m.durationMs)+'</div>'
      +'Collected '+farm(m.farm)+'<div class="gm">Ground seen '+ex(m.groundEx)+'<br>'+kills(m.farm?.kills)+'</div></div>').join('');
  }
  $('#grindHistoryStats').innerHTML=stats(g.historyStats,'map time');
  $('#grindError').textContent=g.historySaveFailed?'History file unavailable. Changes may not persist.':'';
  $('#grindClear').disabled=history.hidden;
  const rows=order((g.maps||[]).slice().reverse());
  mapsEl.hidden=rows.length===0;
  mapsEl.innerHTML=rows.map(m=>{
    const drops=(m.topDrops||[]).map(d=>'<div class="gd"><span>'+esc(d.name)+(d.stack>1?' ×'+esc(String(d.stack)):'')+'</span>'+val(d.value,d.color)+'</div>').join('');
    const state=m.active?(m.resumed?'active · resumed':'active'):(m.resumed?'resumed':'left');
    const stateTag=m.active?' · <span style="color:var(--accent)">'+esc(state)+'</span>':' · '+esc(state);
    return '<div class="grindrow"><div class="gn"><span>'+esc(m.name)+'</span><span>Ground '+val(m.value,m.color)+'</span></div>'
      +'Collected '+farm(m.farm)+'<div class="gm">'+kills(m.farm?.kills)+'</div>'
      +'<div class="gm">'+esc(m.code)+' · lvl '+esc(String(m.level))+' · '+esc(fmtDur(m.durationMs))+' · '+esc(String(m.items||0))+' priced items'+stateTag+'</div>'+drops+'</div>';
  }).join('');

  const top=(g.topDrops||[]).map(d=>'<div class="gd"><span>'+esc(d.name)+(d.stack>1?' ×'+esc(String(d.stack)):'')+'</span>'+val(d.value,d.color)+'</div>').join('');
  topEl.hidden=!top;
  topEl.innerHTML=top ? '<div class="gm" style="color:var(--ink-dim);margin-bottom:3px">Top ground sightings</div>'+top : '';
}
function wireGrind(){
  $('#grindOrder').onchange=renderGrind;
  const t=$('#grindToggle');
  if(t) t.addEventListener('change',()=>{ grindCfg=grindCfg||{}; grindCfg.enabled=t.checked; saveSetting('grind',grindCfg); });
  const h=$('#grindHudToggle');
  if(h) h.addEventListener('change',()=>{ grindCfg=grindCfg||{}; grindCfg.showHud=h.checked; saveSetting('grind',grindCfg); });
  $('#grindFields').onchange=()=>{
    grindCfg.fields=Array.from($$('#grindFields input:checked'),el=>el.value);
    saveSetting('grind',grindCfg);
  };
  $('#grindPosition').onchange=e=>{ grindCfg.position=e.target.value; saveSetting('grind',grindCfg); };
  $('#grindUnit').onchange=e=>{ grindCfg.unit=e.target.value; saveSetting('grind',grindCfg); };
  $('#grindCurrencies').onchange=e=>{
    grindCfg.currencies=e.target.value.split(',').map(n=>n.trim()).filter(n=>n && n.length<=64).slice(0,3);
    e.target.value=grindCfg.currencies.join(', ');
    saveSetting('grind',grindCfg);
  };
  const clear=$('#grindClear'), cancel=$('#grindCancel');
  function arm(on){ clear.textContent=on?'Delete saved maps?':'Clear history'; cancel.hidden=!on; }
  async function send(action){
    try{
      const response=await fetch('/api/grind',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({action})});
      if(!response.ok) throw Error();
      await pollGrind();
    }catch{ $('#grindError').textContent='Could not update map history.'; }
  }
  $('#grindReset').onclick=()=>send('reset');
  clear.onclick=()=>{
    if(cancel.hidden){ arm(true); return; }
    arm(false);
    send('clearHistory');
  };
  cancel.onclick=()=>arm(false);
  $('#session').addEventListener('close',()=>arm(false));
}

/* ── Session drawer ── */
function renderState(){
  const s=state; if(!s) return;
  const hp=Math.max(0,Math.min(100,s.hpPct||0)), mp=Math.max(0,Math.min(100,s.manaPct||0)), es=Math.max(0,Math.min(100,s.esPct||0));
  $('#hpBar').style.width=hp+'%'; $('#mpBar').style.width=mp+'%'; $('#esBar').style.width=es+'%';
  $('#hpNum').textContent=hp.toFixed(0)+'%'; $('#mpNum').textContent=mp.toFixed(0)+'%'; $('#esNum').textContent=es.toFixed(0)+'%';
  const areaName=(s.areaName&&s.areaName!==s.areaCode)?s.areaName:'';
  $('#kAreaName').textContent=areaName||s.areaCode||'—';
  $('#kArea').textContent=s.areaCode||'—';
  const act=s.areaAct||0;
  $('#kAlvl').textContent=(act?'Act '+act+' · ':'')+(s.areaLevel?('lvl '+s.areaLevel):'—');
  $('#kMap').textContent=s.mapVisible?'yes':'no';
  $('#cEnt').textContent=s.entityCount||0;
  $('#cPoi').textContent=s.poiCount||0;
  $('#cMon').textContent=(s.counts&&s.counts.Monster)||0;
  $('#cLm').textContent=s.landmarkCount||0;
  $('#areaChip').textContent=areaName||s.areaCode||'';

  // Runeshape monoliths (from /state): each monolith's value-tier header (best ex · anchor · N holes)
  // with its priced reward rows. Sorted server-side by value; hidden when the area has none.
  const mc=$('#monoCard'), ml=$('#monoList');
  const monos=(s.monoliths||[]).slice().sort((a,b)=>(b.bestEx||0)-(a.bestEx||0));
  if(monos.length){
    mc.hidden=false;
    ml.innerHTML = monos.map(m=>{
      const tier = (m.bestEx||0)>=30 ? '#66e066' : (m.bestEx||0)>=18 ? '#e6c84d' : '#cfcfcf';
      const hdr = (m.bestEx>0?('<b style="color:'+tier+'">'+Math.round(m.bestEx)+'ex</b> · '):'')
                + esc(m.anchor||'?') + ' · ' + (m.holes||0) + 'h' + (m.collected?' · <span style="opacity:.6">collected</span>':'');
      const rows=(m.rewards||[]).filter(r=>r.ex>0).slice(0,6)
        .map(r=>'<div style="display:flex;justify-content:space-between;gap:8px"><span>'+esc(r.name)+(r.count>1?(' ×'+r.count):'')+'</span><span style="opacity:.85">'+Math.round(r.ex)+'ex</span></div>').join('');
      return '<div style="margin:0 0 9px"><div style="margin-bottom:2px">'+hdr+'</div>'
           + '<div style="font-size:12px;opacity:.9;padding-left:8px">'+(rows||'<span style="opacity:.6">no priced rewards</span>')+'</div></div>';
    }).join('');
  } else { mc.hidden=true; ml.innerHTML=''; }

  // Zone leveling notes (from /api/zone): title + note text, hidden when there's nothing to show.
  const zn=$('#zoneNotes');
  if(zone && (zone.notes||'').trim()){
    zn.hidden=false;
    zn.innerHTML='<div class="zt">'+esc(zone.title||zone.name||'')+'</div>'+esc(zone.notes);
  } else { zn.hidden=true; }
  renderExchangeLive();
}

// Poll local state only. The overlay schedules GitHub checks.
let updateBusy=false;
async function checkVersion(){
  if(updateBusy) return;
  updateBusy=true;
  try{
    const v=await getJSON('/api/version');
    $('#updateBanner').hidden=!v.updateAvailable;
    if(!v.updateAvailable) return;
    const message=v.installing?'Downloading...':v.failed?'Update failed. Try again.':
      'Update '+v.latest+' available (you have v'+v.current+')';
    const msg=$('#updateMsg');
    if(msg.textContent!==message) msg.textContent=message;
    $('#updateDownload').href=v.url;
    const button=$('#updateNow');
    button.hidden=!v.canInstall;
    button.dataset.version=v.latest;
  }catch(e){}finally{updateBusy=false;}
}
$('#updateNow').onclick=async function(){
  this.disabled=true;
  try{
    const r=await fetch('/api/update?version='+encodeURIComponent(this.dataset.version),
      {method:'POST',headers:{'Content-Type':'application/json'},body:'{}'});
    if(!r.ok) throw 0;
    await checkVersion();
  }catch(e){ $('#updateMsg').textContent='Update failed. Try again.'; }
  finally{ this.disabled=false; }
};

/* ── expedition planner tab ── */
let expData=null, expSettings=null, expWired=false;
async function pollExpedition(forceControls){
  try{
    expData = await getJSON('/api/expedition');
    if(!expSettings || forceControls){
      expSettings = JSON.parse(JSON.stringify(expData.settings || {}));
      renderExpeditionControls();
    }
    renderExpeditionLive();
  }catch(e){}
}
async function saveExpedition(payload){
  try{
    const r = await fetch('/api/expedition/settings',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload||expSettings)});
    const j = await r.json();
    if(j && j.settings){ expSettings = j.settings; renderExpeditionControls(); }
    notifySave(r.ok && (!j || j.ok !== false));
    pollExpedition(false);
  }catch(e){}
}
async function expAction(act){
  try{
    const r=await fetch('/api/expedition/action',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({action:act})});
    const j=await r.json();
    await pollExpedition(false);
    if(!j.ok && j.error) $('#expStatus').textContent=j.error;
  }catch(e){}
}
const EXP_GOALS={
  Balanced:{runicMonsterWeight:3,runicMonsterLogbookWeight:3,normalMonsterWeight:0.2,chestCurrencyWeight:2,chestLeagueWeight:2,chestMapsWeight:1.2,chestUniquesWeight:1,chestOtherWeight:0.8,monolithExWeight:0.5},
  Currency:{chestCurrencyWeight:8,monolithExWeight:1},
  Logbooks:{runicMonsterLogbookWeight:10,runicMonsterWeight:5},
  Maps:{chestMapsWeight:8},
  Uniques:{chestUniquesWeight:8}
};
const expGoalWeights=name=>({...EXP_GOALS.Balanced,...EXP_GOALS[name]});
function renderExpeditionGoals(){
  if(!expSettings) return;
  const goal = Object.keys(EXP_GOALS).find(name=>{
    const w = expGoalWeights(name);
    return Object.keys(w).every(k=>Math.abs(Number(expSettings[k])-w[k])<1e-4);
  });
  $$('#expGoals [data-expgoal]').forEach(b=>b.classList.toggle('on',b.dataset.expgoal===goal));
  const goalCustom = $('#expGoalCustom');
  if(goalCustom) goalCustom.hidden = !!goal;
}
function renderExpeditionControls(){
  if(!expSettings || !expData) return;
  $$('[data-exp]').forEach(el=>{ el.checked = !!expSettings[el.dataset.exp]; });
  $$('[data-expc]').forEach(el=>{ if(expSettings[el.dataset.expc]) el.value = expSettings[el.dataset.expc]; });
  $$('[data-expn]').forEach(el=>{ const v=expSettings[el.dataset.expn]; if(v!==undefined) el.value = v; });
  $$('[data-exps]').forEach(el=>{ const v=expSettings[el.dataset.exps]; if(v!==undefined) el.value = v; });
  renderExpeditionGoals();

  const runes = expSettings.runeMultipliers || {};
  $('#expRunes').innerHTML = (expData.runeNames || []).map(name =>
    '<label class="row">'+esc(name)+'<input class="numin" type="number" step="0.1" min="0" max="5" data-rune="'+esc(name)+'" value="'+esc(String(runes[name] ?? 1))+'"></label>').join('');
  $$('#expRunes [data-rune]').forEach(input=>input.onchange=()=>{
    const weights = expSettings.runeMultipliers ||= {};
    const value = Number.isFinite(input.valueAsNumber) ? Math.min(5,Math.max(0,input.valueAsNumber)) : 1;
    input.value = value;
    if(value===1) delete weights[input.dataset.rune];
    else weights[input.dataset.rune] = value;
    saveExpedition();
  });

  const present = new Set(expData.presentDangerKeys || []);
  const warns = new Set(expSettings.warnKeys || []);
  const dc = $('#expDangerChips');
  if(dc && expData.dangerCatalog){
    dc.innerHTML = expData.dangerCatalog.map(d=>{
      const on = warns.has(d.key);
      const here = present.has(d.key);
      const style = on ? 'border-color:#e05252;background:rgba(224,82,82,.22);color:#ffaaaa' : '';
      const dot = here ? '<span style="display:inline-block;width:7px;height:7px;border-radius:50%;background:#ff5555;margin-right:5px" title="Present in current area"></span>' : '';
      return '<button class="chip'+(on?' on':'')+'" data-warn="'+esc(d.key)+'" style="'+style+'">'+dot+esc(d.label)+'</button>';
    }).join('');
    $$('#expDangerChips [data-warn]').forEach(b=>b.onclick=()=>{
      const k=b.dataset.warn;
      const set=new Set(expSettings.warnKeys||[]);
      if(set.has(k)) set.delete(k); else set.add(k);
      expSettings.warnKeys=[...set];
      renderExpeditionControls();
      saveExpedition();
    });
  }

  const ut = $('#expUpsideTable');
  if(ut && expData.upsideCatalog){
    const rw = expSettings.remnantWeights || {};
    ut.innerHTML = expData.upsideCatalog.map(u=>{
      const cur = rw[u.key] || {multiplier:u.defMult, increase:u.defInc};
      return '<div style="display:flex;align-items:center;justify-content:space-between;gap:6px;padding:6px 8px;border:1px solid var(--border);border-radius:6px;font-size:12px">'
        +'<span>'+esc(u.label)+'</span>'
        +'<span style="display:flex;gap:4px;align-items:center">'
        +'<span style="opacity:.6">×</span><input class="numin" type="number" step="0.05" min="0" max="10" style="width:52px" data-rwk="'+esc(u.key)+'" data-rwf="multiplier" value="'+cur.multiplier+'">'
        +'<span style="opacity:.6">+</span><input class="numin" type="number" step="0.05" min="0" max="10" style="width:52px" data-rwk="'+esc(u.key)+'" data-rwf="increase" value="'+cur.increase+'">'
        +'</span></div>';
    }).join('');
    $$('#expUpsideTable [data-rwk]').forEach(inp=>inp.onchange=()=>{
      const k=inp.dataset.rwk, f=inp.dataset.rwf;
      expSettings.remnantWeights = expSettings.remnantWeights || {};
      expSettings.remnantWeights[k] = expSettings.remnantWeights[k] || {multiplier:1, increase:0};
      expSettings.remnantWeights[k][f] = parseFloat(inp.value)||0;
      saveExpedition();
    });
  }
}
function renderExpeditionLive(){
  const d = expData; if(!d) return;
  const st = $('#expStatus');
  if(!d.settings?.enabled) st.textContent = 'Planner disabled';
  else if(d.settings.pricesOnly) st.textContent = 'Prices only';
  else if(!d.hasEncounter) st.textContent = 'No expedition in area';
  else if(d.detonated) st.textContent = 'detonated';
  else st.textContent = (d.isLogbook ? 'Logbook · ' : 'Map · ') + d.searchState;

  const goal = $('[data-exps="goal"]'), prices = !!expSettings.pricesOnly;
  goal.disabled = prices;
  const priced = d.monoliths?.some(m=>m.ex>0);
  for(const opt of goal.options) opt.disabled = opt.value==='MostMoney' ? !priced :
    opt.value==='BestRunes' ? !d.hasSpread : opt.value==='FewestRunes' && !d.hasRuneSites;
  const hints = {
    Current:'Use your target weights and the usual recipe bonuses.',
    BestRunes:'Give new spread runes four times their usual points, with the largest bonus on early blasts.',
    MostMoney:'Give monolith rewards 10 points per Exalted and skip rune and recipe size bonuses.',
    FewestRunes:'Favor recipes with fewer rune slots by dividing an early blast bonus by the recipe size.'
  };
  $('#expGoalHint').textContent = (goal.selectedOptions[0]?.disabled ? 'Using current behaviour. ' : hints[goal.value]+' ') +
    (!d.hasRuneSites ? 'Rune goals need Grand Expedition recipes. ' : !d.hasSpread ? 'Best runes needs known spread slots. ' : '') +
    (priced ? '' : 'Most money needs a priced monolith.');
  $('#expRouteHint').hidden = prices;
  $('#expValues').innerHTML = (d.monoliths?.length ? '<strong>Best reward per monolith</strong>' : '') + (d.monoliths||[]).map((m,i)=>
    '<div'+(i===0 && m.ex>0?' style="color:#ffd24d"':'')+'>('+esc(String(m.x))+', '+esc(String(m.y))+') '+esc(m.name || 'Monolith')+' &middot; '+(m.ex>0 ? m.ex.toFixed(1)+' ex' : 'unpriced')+'</div>').join('');
  const btnStart = $('#expStart'), btnStop = $('#expStop');
  if(btnStart){
    btnStart.disabled = prices || !!d.startBlockedReason;
    btnStart.title=d.startBlockedReason||'';
    btnStart.textContent = d.searchState==='stopped' && d.plan?.steps?.length ? 'New route' : 'Start search';
  }
  if(btnStop) btnStop.hidden = prices || d.searchState !== 'searching';
  $('#expClear').disabled = prices;

  const present = new Set(d.presentDangerKeys || []);
  $$('#expDangerChips [data-warn]').forEach(b=>{
    const has = present.has(b.dataset.warn);
    b.style.boxShadow = has ? '0 0 0 1px rgba(255,100,100,.7)' : '';
  });

  const sum = $('#expSummary');
  if(sum){
    if(!d.hasEncounter){
      sum.innerHTML = '<span style="opacity:.65;font-size:12px">Enter a map or Logbook with an Expedition encounter to scan remnants and plan explosive placement.</span>';
    } else {
      const chip = (k,v,col)=>'<span class="chip" style="cursor:default'+(col?';color:'+col:'')+'">'+k+': <b>'+v+'</b></span>';
      sum.innerHTML =
        chip('Explosives', d.counterVerified ? d.remainingExplosives+'/'+d.totalExplosives : 'HUD count unavailable', '#ffd24d') +
        chip('Radius', Math.round(d.radiusGrid)+'g'+(d.radiusBonusPct?' (+'+d.radiusBonusPct+'%)':'')) +
        chip('Range', Math.round(d.rangeGrid)+'g'+(d.rangeBonusPct?' (+'+d.rangeBonusPct+'%)':'')) +
        chip('Remnants', d.remnantCount) +
        chip('Runic', d.runicCount, '#73a6ff') +
        chip('Chests', d.chestCount, '#e6c84d') +
        (d.rareCurrencyChestCount ? chip('Rare currency', d.rareCurrencyChestCount, '#ffd24d') : '') +
        (d.monolithCount ? chip('Monoliths', d.monolithCount+' ('+Math.round(d.monolithTotalEx)+'ex)', '#66e066') : '') +
        (d.caveCount ? chip('Caves', d.caveCount, '#66e066') : '') +
        (d.bossCount ? chip('Boss', d.bossCount, '#ff7300') : '') +
        (d.warningCount ? chip('Avoid (Red X)', d.warningCount, '#ff6666') : '');
    }
  }

  const sw = $('#expStepsWrap'), tbl = $('#expStepsTbl'), hdr = $('#expScoreHdr');
  if(!prices && d.plan && d.plan.steps && d.plan.steps.length){
    sw.hidden = false;
    hdr.innerHTML = 'Best Score: <b style="color:#66e066">'+d.plan.totalScore.toFixed(2)+'</b>'
      + (d.plan.totalMonolithEx>0 ? ' · Planned rewards: <b style="color:#ffd24d">'+Math.round(d.plan.totalMonolithEx)+'ex</b>' : '')
      + ' · '+d.plan.iterations+' iters · '+(d.plan.elapsedMs/1000).toFixed(1)+'s'
      + (d.plan.warningsHit>0 ? ' · <b style="color:#ff6666">WARNING: '+d.plan.warningsHit+' avoided remnant(s) hit</b>' : ' · <span style="color:#66e066">0 warnings hit</span>');
    tbl.innerHTML = '<tr style="border-bottom:1px solid var(--border);opacity:.7;text-align:left"><th>#</th><th>Grid</th><th>+Score</th><th>Running</th><th>+Rem</th><th>+Loot</th><th>Warn</th><th>Runes and rewards</th></tr>'
      + d.plan.steps.map(s=>'<tr style="border-bottom:1px solid rgba(255,255,255,.05)">'
        +'<td style="padding:3px 6px;color:#ffd24d">#'+s.index+'</td>'
        +'<td style="padding:3px 6px">('+s.x+','+s.y+')</td>'
        +'<td style="padding:3px 6px;color:#66e066">+'+s.scoreDiff.toFixed(2)+'</td>'
        +'<td style="padding:3px 6px">'+s.runningScore.toFixed(2)+'</td>'
        +'<td style="padding:3px 6px">'+(s.newRemnants||'-')+'</td>'
        +'<td style="padding:3px 6px">'+(s.newLoot||'-')+'</td>'
        +'<td style="padding:3px 6px;color:'+(s.warnings?'#ff5555':'inherit')+'">'+(s.warnings||'-')+'</td>'
        +'<td style="padding:3px 6px;color:#ffd24d">'+esc(s.note||'')+'</td></tr>').join('');
  } else { sw.hidden = true; }

  const rw = $('#expRemnantsWrap'), rl = $('#expRemnantsList');
  if(d.remnants && d.remnants.length){
    rw.hidden = false;
    rl.innerHTML = d.remnants.map(r=>{
      const bad = !!r.warning;
      const bdr = bad ? 'border-color:#e05252;background:rgba(224,82,82,.10)' : '';
      return '<div style="padding:6px 8px;border:1px solid var(--border);border-radius:6px;'+bdr+'">'
        +'<div style="display:flex;justify-content:space-between;margin-bottom:2px"><span style="opacity:.7">('+r.x+','+r.y+')</span>'
        +(bad ? '<b style="color:#ff6666">X '+esc(r.warning)+'</b>' : '<span style="color:#66e066">Safe</span>')+'</div>'
        +'<div style="opacity:.85;line-height:1.35">'+r.mods.map(m=>'<span style="color:'+(m.startsWith('-')?'#f28b82':'#81c995')+'">'+esc(m)+'</span>').join(' · ')+'</div></div>';
    }).join('');
  } else { rw.hidden = true; }
}
function wireExpedition(){
  if(expWired) return; expWired=true;
  $('#expStart')?.addEventListener('click',()=>expAction('start'));
  $('#expStop')?.addEventListener('click',()=>expAction('stop'));
  $('#expClear')?.addEventListener('click',()=>expAction('clear'));
  $('#expRuneReset').addEventListener('click',()=>{
    if(!expSettings)return;
    expSettings.runeMultipliers = {};
    renderExpeditionControls();
    saveExpedition();
  });
  $('#expReset')?.addEventListener('click',()=>saveExpedition({resetDefaults:true}).then(()=>pollExpedition(true)));
  $$('#expGoals [data-expgoal]').forEach(b=>b.addEventListener('click',()=>{
    if(!expSettings) return;
    Object.assign(expSettings, expGoalWeights(b.dataset.expgoal));
    renderExpeditionControls();
    saveExpedition();
  }));
  $$('[data-exp]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.exp]=el.checked; saveExpedition(); }));
  $$('[data-expc]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.expc]=el.value; saveExpedition(); }));
  $$('[data-expn]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.expn]=parseFloat(el.value)||0; renderExpeditionGoals(); saveExpedition(); }));
  $$('[data-exps]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.exps]=el.value; saveExpedition(); }));
}

initNavigation();
wireSettings(); wireHotkeys(); wireHpBars(); wireTerrain(); wireGround(); wireHover(); wireStashValue(); wireMono(); wireExchange(); wireRitualAdvisor(); wireExpedition(); wireGrind(); wireWaystone(); wireGuidance(); wireCharacter();
loadIcons().then(loadFilters);
tick(); setInterval(()=>{ if(!document.hidden) tick(); }, 1000); // idle while the window is hidden
checkVersion(); setInterval(()=>{ if(!document.hidden) checkVersion(); }, 3000);
</script>
</body>
</html>
""";
}
