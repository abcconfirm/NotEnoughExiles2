namespace POE2Radar.Overlay.Web;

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
    --bg:#15171b; --bg2:#1a1d22; --panel:#1c1f25; --panel2:#272b33;
    --line:#383e49; --line-soft:#282c35;
    --ink:#e9ecf1; --ink-dim:#bcc3cf; --ink-faint:#98a1b0;
    --accent:#4fc3a1; --bright:#8fe3cb; --deep:#2c6656;
    --blood:#b34e60; --blood-bright:#ff788a; --good:var(--accent); --poi:#65d5ee;
    --rare:#f1e36b; --magic:#819bff; --unique:#ef965a; --normal:#cdc6b4;
    --shadow:none;
  }
  *{box-sizing:border-box}
  input,select,textarea{font:inherit; font-size:12px; color:var(--ink); background:var(--bg); border:1px solid var(--line); border-radius:3px; padding:3px 7px}
  html,body{height:100%}
  body{margin:0; background:var(--bg); color:var(--ink); font:13px/1.4 "Segoe UI Variable Text","Segoe UI",sans-serif;
    display:flex; flex-direction:column; overflow:hidden; font-variant-numeric:tabular-nums}
  .shell{display:grid; grid-template-columns:216px minmax(0,1fr); grid-template-rows:auto minmax(0,1fr); flex:1; min-height:0}
  header{display:flex; align-items:center; gap:10px; min-width:0; height:40px; padding:0 12px; border-bottom:1px solid var(--line-soft)}
  .pageTitle{margin:0; font-size:15px; font-weight:600; white-space:nowrap}
  .hgap{flex:1}
  .conn{display:flex; align-items:center; gap:9px; font-size:11px; color:var(--ink-dim);}
  .dot{width:9px; height:9px; border-radius:50%; background:var(--blood); box-shadow:0 0 0 0 rgba(214,88,74,.5); }
  .conn.live .dot{background:var(--good)}
  .area-chip{min-width:0; white-space:nowrap; overflow:hidden; text-overflow:ellipsis; color:var(--ink-dim); font-size:12px}
  .area-chip b{color:var(--bright); font-weight:600}

  /* ── body grid ── */
  .body{display:grid; grid-template-columns:minmax(0,1fr) 248px; min-height:0}
  aside{grid-column:2; grid-row:1; overflow:auto; background:var(--bg2); border-left:1px solid var(--line-soft); padding:12px}
  main{display:grid; grid-template-columns:minmax(0,1fr); grid-template-rows:auto minmax(0,1fr); min-height:0; min-width:0; grid-column:1; grid-row:1}
  /* The view is always the flexible row, also while the narrow page picker is hidden. */
  .view{grid-row:2; overflow:auto; padding:10px 12px 24px; min-height:0}
  [data-view=console]{display:flex; flex-direction:column; gap:8px}
  .logTools{display:flex; gap:8px; align-items:center}
  #logLines{flex:1; overflow:auto; font:13px/1.5 Consolas,monospace; white-space:pre-wrap; overflow-wrap:anywhere}
  #logLines .error{color:var(--blood-bright)}

  /* ── feature list ── */
  nav{grid-row:1/-1; display:flex; flex-direction:column; min-height:0; background:var(--bg2); border-right:1px solid var(--line-soft)}
  .navfind{padding:7px 8px}
  nav .navfind input{width:100%; min-width:0; height:26px; padding:2px 8px; border-radius:3px}
  #navList{flex:1; overflow:auto; padding:0 0 10px}
  nav h2,aside h2{color:var(--ink-faint); font-size:11px; font-weight:600; margin:8px 10px 2px}
  aside h2{margin:0 0 10px}
  .navitem{display:flex; align-items:center; padding-right:10px; border-left:2px solid transparent}
  .navitem:hover{background:var(--panel2)}
  .navitem:has(.tab.on){background:#243430; border-left-color:var(--accent)}
  .tab{display:flex; flex:1; min-width:0; align-items:center; gap:8px; height:27px; padding:0 8px; border:0;
    background:none; color:var(--ink-dim); font:inherit; text-align:left; cursor:pointer}
  .tab svg{flex:none; width:15px; height:15px; fill:none; stroke:currentColor; stroke-width:1.7; stroke-linejoin:round; stroke-linecap:round}
  .navitem:hover .tab,.tab.on{color:var(--ink)}
  .tab.on svg{color:var(--accent)}
  .navnone{padding:8px 10px; color:var(--ink-faint); font-size:12px}
  [hidden]{display:none!important}

  /* ── vitals ── */
  .vital{margin-bottom:18px}
  .vital .vlabel{display:flex; justify-content:space-between; font-size:11px; color:var(--ink-dim); margin-bottom:6px}
  .vital .vlabel .num{color:var(--ink); font-weight:600}
  .bar{height:9px; border:1px solid var(--line); background:var(--bg); border-radius:1px; overflow:hidden; position:relative}
  .bar > i{display:block; height:100%; transition:width .35s ease}
  .bar.hp > i{background:linear-gradient(90deg,#6e1f18,var(--blood-bright))}
  .bar.es > i{background:linear-gradient(90deg,#1f6e63,#33e0c4)}
  .bar.mana > i{background:linear-gradient(90deg,#23306e,var(--magic))}

  .sect{font-family:inherit; font-size:12px; color:var(--accent); margin:24px 0 12px; display:flex; align-items:center; gap:10px}
  .sect::after{content:""; flex:1; height:1px; background:linear-gradient(90deg,var(--line),transparent)}

  .kv{display:flex; justify-content:space-between; padding:5px 0; border-bottom:1px solid var(--line-soft); font-size:12px}
  .kv span:first-child{color:var(--ink-faint);}
  .kv span:last-child{color:var(--ink); font-weight:500}

  .tally{display:grid; grid-template-columns:1fr 1fr; gap:7px; margin-top:4px}
  .tally .t{border:1px solid var(--line-soft); background:var(--panel); padding:9px 10px; border-radius:6px}
  .tally .t .n{font-size:20px; font-weight:600; color:var(--bright); font-family:inherit; line-height:1}
  .tally .t .l{font-size:11px; color:var(--ink-faint); margin-top:4px}

  /* ── zone leveling notes ── */
  .znotes{margin-top:12px; padding:11px 13px; border:1px solid var(--line-soft); border-left:2px solid var(--deep); border-radius:6px; background:var(--panel); white-space:pre-wrap; font-size:11px; line-height:1.5; color:var(--ink-dim); max-height:240px; overflow:auto}
  .znotes .zt{font-family:inherit; font-size:11px; color:var(--bright); margin-bottom:6px; white-space:normal}
  .grindctl{display:flex; align-items:center; justify-content:space-between; gap:8px; margin-bottom:8px}
  .grindctl .chip{padding:5px 9px; font-size:11px}
  .grindsum .kv{font-size:11px; padding:3px 0}
  .grindsum .kv span:last-child{text-align:right}
  .grindlist{margin-top:8px; padding:8px 9px; font-size:11px; max-height:220px}
  .grindrow{padding:5px 0; border-bottom:1px solid var(--line-soft)}
  .grindrow:last-child{border-bottom:0; padding-bottom:0}
  .grindrow .gn{display:flex; justify-content:space-between; gap:6px; color:var(--ink)}
  .grindrow .gm{color:var(--ink-faint); font-size:11px; margin-top:1px}
  .grindrow .gd{display:flex; justify-content:space-between; gap:8px; font-size:11px; color:var(--ink-dim); margin-top:2px}
  .grindempty{color:var(--ink-faint); font-size:11px}
  .grindnote{font-size:11px; margin-top:8px; color:var(--ink-faint)}

  /* ── atlas tab ── */
  .arow{display:grid; grid-template-columns:minmax(200px,2fr) minmax(120px,1.4fr) 120px; gap:10px; align-items:center;
        padding:5px 10px; border-bottom:1px solid var(--line); font-size:13px}
  .arow.ahead{font-weight:600; color:var(--ink-dim); border-bottom:1px solid var(--line); position:sticky; top:0; background:var(--panel)}
  .arow.val{background:rgba(255,168,38,.07)}
  .arow .acode{font-family:ui-monospace,Consolas,monospace; color:var(--ink)}
  .arow.val .acode{color:var(--bright)}
  .arow .aname{color:var(--ink-dim)}
  .arow .aid{display:inline-block; min-width:22px; color:var(--ink-dim); font-family:ui-monospace,Consolas,monospace}
  .rin{color:#6ee787; font-weight:600} .rno{color:var(--ink-dim); opacity:.5}
  .arow.nrow{grid-template-columns:60px minmax(90px,1fr) minmax(200px,2fr) 130px; cursor:pointer}
  .arow.nrow:hover{background:rgba(255,255,255,.04)}
  .arow.nrow.sel{background:rgba(60,220,255,.16); outline:1px solid var(--edge,#3cdcff)}
  .amono{font-family:ui-monospace,Consolas,monospace; color:var(--ink-dim); font-size:12px}
  .ntag{font-size:11px; font-weight:600; padding:0 6px; border-radius:8px; border:1px solid var(--line); margin-right:3px}
  .ntag.tc{color:#ff9f43;border-color:#a35a00} .ntag.tv{color:var(--ink-dim)} .ntag.tu{color:#6ee787;border-color:#2f6b3f}
  .ntag.tk{color:#73a6ff;border-color:#2a4a80} .ntag.ts{color:#c98bff;border-color:#5a3a80}
  .akind{font-size:11px; font-weight:600; padding:1px 8px; border-radius:10px; border:1px solid var(--line); color:var(--ink-dim)}
  .akind.k-boss{color:#ff7300; border-color:#ff7300} .akind.k-unique{color:#ff9f43; border-color:#a35a00}
  .akind.k-tower{color:#73a6ff; border-color:#2a4a80} .akind.k-merchant{color:#c98bff; border-color:#5a3a80}

  /* ── controls ── */
  .controls{display:flex; flex-wrap:wrap; gap:8px; align-items:center; margin-bottom:16px}
  .chip{
    font-size:11px; color:var(--ink-dim);
    border:1px solid var(--line-soft); background:var(--panel); padding:6px 12px; border-radius:14px; cursor:pointer;
    transition:all .15s;
  }
  .chip:hover{border-color:var(--deep); color:var(--ink)}
  .chip.on{background:var(--deep); border-color:var(--accent); color:var(--ink); font-weight:600}
  .chips{display:flex; flex-wrap:wrap; gap:6px; margin:4px 0 12px}
  input[type=search]{
    font-family:inherit; font-size:12px; color:var(--ink); background:var(--bg);
    border:1px solid var(--line); border-radius:6px; padding:7px 12px; min-width:200px; flex:1;
  }
  input[type=search]:focus{outline:none; border-color:var(--deep)}
  input[type=search]::placeholder{color:var(--ink-faint)}

  /* ── tables ── */
  table{width:100%; border-collapse:collapse; font-size:12px}
  thead th{
    text-align:left; font-weight:500; font-size:11px;
    color:var(--ink-faint); padding:8px 10px; border-bottom:1px solid var(--line); position:sticky; top:-22px;
    background:var(--bg);
  }
  tbody td{padding:7px 10px; border-bottom:1px solid var(--line-soft); white-space:nowrap}
  tbody tr:hover{background:rgba(98,223,189,.05)}
  .meta{color:var(--ink-faint); font-size:11px; max-width:380px; overflow:hidden; text-overflow:ellipsis}
  .rar-Normal{color:var(--normal)} .rar-Magic{color:var(--magic)} .rar-Rare{color:var(--rare)} .rar-Unique{color:var(--unique)}
  .pill{font-size:11px; padding:2px 7px; border-radius:10px; border:1px solid currentColor}
  .friendly{color:var(--good)} .hostile{color:var(--blood-bright)}
  .num-r{text-align:right; color:var(--ink-dim)}
  .hpbar{width:60px; height:6px; border:1px solid var(--line); border-radius:1px; overflow:hidden; display:inline-block; vertical-align:middle}
  .hpbar > i{display:block; height:100%; background:linear-gradient(90deg,#6e1f18,var(--blood-bright))}

  .lm{display:flex; align-items:center; gap:14px; padding:11px 14px; border:1px solid var(--line-soft); border-radius:3px; margin-bottom:8px; background:var(--panel)}
  .lm:hover{border-color:var(--deep)}
  .lm .name{font-family:inherit; font-size:15px; color:var(--bright);}
  .lm .path{font-size:11px; color:var(--ink-faint); overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .lm .dist{margin-left:auto; font-family:inherit; color:var(--ink); font-size:14px; flex:none}
  .lm .dist small{color:var(--ink-faint); font-size:11px; display:block; text-align:right}

  .empty{color:var(--ink-faint); text-align:center; padding:60px 0; font-family:inherit; font-size:15px}
  ::-webkit-scrollbar{width:10px;height:10px}
  ::-webkit-scrollbar-thumb{background:var(--line); border-radius:5px; border:2px solid var(--bg)}
  ::-webkit-scrollbar-track{background:transparent}

  /* ── console / control panel ── */
  .panel-grid{display:grid; grid-template-columns:repeat(auto-fill,minmax(min(100%,340px),1fr)); gap:10px; align-items:start}
  .card{border:1px solid var(--line); border-radius:4px; background:var(--panel); padding:18px 22px; box-shadow:var(--shadow)}
  .card h3{font-family:inherit; font-size:12px; color:var(--accent); margin:0 0 8px}
  .card h3 .tag{color:var(--ink-faint); font-size:11px;}
  .row{display:flex; align-items:center; justify-content:space-between; gap:16px; padding:11px 0; border-bottom:1px solid var(--line-soft)}
  .row:last-child{border-bottom:none}
  .row .rl{font-size:12px; color:var(--ink); min-width:0}
  .row .rl small{display:block; color:var(--ink-faint); font-size:11px; margin-top:3px; line-height:1.4}
  .sw{position:relative; width:44px; height:23px; flex:none; cursor:pointer; display:inline-block}
  .sw input{opacity:0; width:0; height:0; position:absolute}
  .sw .track{position:absolute; inset:0; background:var(--bg); border:1px solid var(--line); border-radius:12px; transition:.2s}
  .sw .knob{position:absolute; top:3px; left:3px; width:15px; height:15px; border-radius:50%; background:var(--ink-faint); transition:.2s}
  .sw input:checked ~ .track{background:var(--deep); border-color:var(--accent)}
  .sw input:checked ~ .knob{transform:translateX(21px); background:var(--bright); box-shadow:0 0 9px -1px var(--bright)}
  .numin{font-family:inherit; font-size:12px; color:var(--ink); background:var(--bg); border:1px solid var(--line); border-radius:6px; padding:6px 9px; width:96px; text-align:right}
  .numin:focus{outline:none; border-color:var(--deep)}
  .ro{color:var(--bright); font-family:inherit; font-size:14px}
  .hint-row{color:var(--ink-faint)!important; font-size:11px!important;}
  .saved{font-size:11px; color:var(--good); opacity:0; transition:opacity .3s}
  .saved.show{opacity:1}

  /* ── icon / mechanic style editors ── */
  .stylerow{display:flex; align-items:center; gap:9px; padding:9px 0; border-bottom:1px solid var(--line-soft); flex-wrap:wrap}
  .stylerow:last-child{border-bottom:none}
  .stylerow .nm{flex:1 1 110px; min-width:90px; font-size:12px; color:var(--ink)}
  .stylerow .sw{width:38px; height:20px}
  .stylerow .sw .knob{width:13px; height:13px}
  .stylerow .sw input:checked ~ .knob{transform:translateX(18px)}
  input[type=color]{width:30px; height:24px; padding:0; border:1px solid var(--line); background:var(--bg); border-radius:6px; cursor:pointer; flex:none}
  input[type=range].op{width:78px; accent-color:var(--accent); flex:none}
  .opv{font-size:11px; color:var(--ink-faint); width:30px; text-align:right}
  .numin.sz{width:56px}
  .mechrow{border:1px solid var(--line-soft); border-radius:3px; background:var(--panel2); padding:10px 12px; margin-bottom:8px}
  .mechrow .top{display:flex; align-items:center; gap:9px; margin-bottom:8px}
  .modgroups{display:flex; flex-wrap:wrap; align-items:center; gap:5px; margin:6px 0}
  .modgroup{display:inline-flex; flex-wrap:wrap; align-items:center; gap:4px; border:1px solid var(--line); border-radius:4px; padding:4px; cursor:pointer}
  .modgroup.active{border-color:var(--accent); background:var(--panel)}
  .modterm{display:inline-flex; gap:4px; align-items:center; padding:2px 5px; border-radius:4px; background:rgba(98,223,189,.14)}
  .modterm button{border:0; background:none; color:var(--ink-dim); cursor:pointer; padding:0 2px}
  .modedit{display:flex; gap:5px; align-items:center; margin-bottom:8px}
  .modedit input{flex:1; min-width:0; margin:0}
  .mechrow .top input.mname{flex:1; font-family:inherit; font-size:12px; color:var(--ink); background:var(--bg); border:1px solid var(--line); border-radius:6px; padding:5px 9px}
  .mechrow .matchin{width:100%; font-family:inherit; font-size:11px; color:var(--ink-dim); background:var(--bg); border:1px solid var(--line); border-radius:6px; padding:5px 9px; margin-bottom:8px}
  .mechrow .ctl{display:flex; align-items:center; gap:9px; flex-wrap:wrap}
  .mcats{display:flex; align-items:center; gap:6px; flex-wrap:wrap; margin-bottom:8px}
  .mcats-lbl{font-size:11px; color:var(--ink-faint); margin-right:2px}
  .mcats-hint{font-size:11px; color:var(--ink-faint)}
  .catchip{display:inline-flex; align-items:center; font-size:11px; color:var(--ink-dim); background:var(--bg); border:1px solid var(--line); border-radius:10px; padding:2px 9px; cursor:pointer; user-select:none}
  .catchip:hover{border-color:var(--deep)}
  .catchip.on{color:var(--bg); background:var(--accent); border-color:var(--bright); font-weight:600}
  .catchip input{display:none}
  /* Display-rule rows: collapsed one-line header, expand to the full editor. */
  .drrow{padding:8px 12px}
  .drhead{display:flex; align-items:center; gap:9px; cursor:pointer}
  .drhead .sw{flex:none}
  .drcaret{color:var(--ink-faint); width:10px; font-size:11px; flex:none}
  .drswatch{width:15px; height:15px; flex:none; display:inline-flex}
  .drswatch svg{width:15px; height:15px; display:block}
  .drnm{font-weight:600; color:var(--ink); white-space:nowrap; flex:none; max-width:200px; overflow:hidden; text-overflow:ellipsis}
  .drsum{flex:1 1 auto; min-width:0; color:var(--ink-faint); font-size:11px; white-space:nowrap; overflow:hidden; text-overflow:ellipsis}
  .drbadges{display:inline-flex; gap:4px; flex:none}
  .drbadge{font-size:11px; color:var(--ink-dim); border:1px solid var(--line); border-radius:8px; padding:1px 6px; white-space:nowrap}
  .drbadge.hide{color:var(--blood-bright); border-color:var(--blood)}
  .drrow.off .drnm,.drrow.off .drsum,.drrow.off .drswatch{opacity:.45}
  .drbody{margin-top:10px; padding-top:10px; border-top:1px solid var(--line-soft)}
  .drbody .top{align-items:center; margin-bottom:8px}
  .drord{display:inline-flex; gap:2px; flex:none}
  .drhead .delbtn{flex:none}
  .ordbtn{font-size:11px; line-height:1; color:var(--ink-dim); background:var(--bg); border:1px solid var(--line); border-radius:6px; padding:3px 6px; cursor:pointer}
  .ordbtn:hover{color:var(--bright); border-color:var(--deep)}
  .drconds{display:flex; align-items:center; gap:10px; flex-wrap:wrap; margin-bottom:8px}
  .drsel{display:inline-flex; align-items:center; gap:5px; font-size:11px; color:var(--ink-faint)}
  .drsel select{font-family:inherit; font-size:11px; color:var(--ink); background:var(--bg); border:1px solid var(--line); border-radius:6px; padding:3px 6px}
  .drsel select:hover{border-color:var(--deep)}
  .drflag{display:inline-flex; align-items:center; gap:5px; font-size:11px; color:var(--ink-dim); cursor:pointer; user-select:none; white-space:nowrap}
  .dr-hideflag{color:var(--blood-bright)}
  .drrow.hideon{opacity:.72}
  .drrow.hideon .iconpick,.drrow.hideon .dr-color,.drrow.hideon .dr-op,.drrow.hideon .dr-size,.drrow.hideon .dr-label,.drrow.hideon .opv{opacity:.4; pointer-events:none}
  /* consolidated HP-bar card: per-rarity grid + shared geometry footer */
  .hpgrid{display:grid; grid-template-columns:30px 56px 1fr 44px 1fr; gap:9px 11px; align-items:center; padding:4px 0 2px}
  .hpgrid input[type=checkbox]{margin:0; justify-self:center}
  .hpgrid .hph{font-size:11px; color:var(--ink-faint); text-align:right}
  .hpgrid .hph:first-child{text-align:left}
  .hpgrid .hpr{font-size:12px; color:var(--ink)}
  .hpgrid .numin{width:100%; min-width:0; padding:5px 8px}
  .hpgrid input[type=color]{width:100%}
  .hpshared{display:flex; gap:16px; flex-wrap:wrap; margin-top:10px; padding-top:11px; border-top:1px solid var(--line-soft)}
  .hpshared label{display:flex; align-items:center; gap:7px; font-size:11px; color:var(--ink-dim)}
  .hpshared .numin{width:62px}
  .delbtn{font-family:inherit; font-size:11px; color:var(--blood-bright); background:transparent; border:1px solid var(--line); border-radius:6px; padding:4px 9px; cursor:pointer; flex:none}
  .trow-ctl{display:flex; align-items:center; gap:9px; flex:none}

  /* ── SVG icon picker (replaces the plain shape <select>): a button showing the chosen icon's
       silhouette + name, opening a shared popup grid of icon previews. ── */
  .iconpick{display:inline-flex; align-items:center; gap:6px; min-width:104px; background:var(--bg); border:1px solid var(--line); border-radius:6px; padding:3px 7px; cursor:pointer; flex:none}
  .iconpick:hover{border-color:var(--deep)}
  .iconpick .ipreview{width:15px; height:15px; flex:none; display:inline-flex; color:var(--ink)}
  .iconpick .ipreview svg{width:15px; height:15px; display:block}
  .iconpick .ipname{font-size:11px; color:var(--ink); white-space:nowrap; overflow:hidden; text-overflow:ellipsis}
  .iconpick .ipcar{margin-left:auto; color:var(--ink-faint); font-size:8px}
  #iconPop{position:fixed; z-index:1000; display:none; background:var(--panel2); border:1px solid var(--deep); border-radius:4px; box-shadow:var(--shadow); padding:8px; max-height:300px; overflow:auto}
  #iconPop.open{display:block}
  /* Add-rule picker modal: browse live entities + terrain tiles. */
  #pickPop{position:fixed; inset:0; z-index:1100; display:none; background:rgba(0,0,0,.62); padding:6vh 4vw}
  #pickPop.open{display:flex; justify-content:center; align-items:flex-start}
  .pickbox{display:flex; flex-direction:column; width:min(760px,100%); max-height:88vh; background:var(--panel); border:1px solid var(--deep); border-radius:6px; box-shadow:var(--shadow); overflow:hidden}
  .pickhead{display:flex; align-items:center; gap:10px; padding:12px 14px; border-bottom:1px solid var(--line)}
  .pickhead #pickSearch{flex:1; font-family:inherit; font-size:13px; color:var(--ink); background:var(--bg); border:1px solid var(--line); border-radius:3px; padding:8px 11px}
  .pickkinds{display:inline-flex; gap:3px}
  .pickclose{font-size:13px; color:var(--ink-dim); background:transparent; border:1px solid var(--line); border-radius:3px; padding:6px 10px; cursor:pointer}
  .pickclose:hover{color:var(--blood-bright); border-color:var(--blood)}
  .picklist{overflow:auto; padding:4px 0}
  .pickrow{display:flex; align-items:center; gap:10px; padding:7px 14px; cursor:pointer; border-bottom:1px solid var(--line-soft)}
  .pickrow:hover{background:var(--panel2)}
  .pickbadge{flex:none; font-size:11px; color:var(--ink-dim); background:var(--bg); border:1px solid var(--line); border-radius:8px; padding:2px 7px; min-width:58px; text-align:center}
  .pickbadge.tile{color:var(--poi); border-color:var(--poi)}
  .pickbadge.entity{color:var(--accent)}
  .pickbadge.mod{color:#26d9c0; border-color:#1c9e8c}
  .pickcount{flex:none; font-size:11px; color:var(--ink-dim); font-family:inherit}
  .picknm{flex:none; font-weight:600; color:var(--ink); max-width:230px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .picksub{flex:1; min-width:0; color:var(--ink-faint); font-size:11px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .pickrar{flex:none; font-size:11px; color:var(--rare)}
  .pickempty{padding:24px 14px; color:var(--ink-faint); text-align:center}
  .pickfoot{padding:9px 14px; border-top:1px solid var(--line); color:var(--ink-faint); font-size:11px}
  /* Landmarks tab rows */
  .lmrow{display:flex; align-items:center; gap:10px; padding:6px 0; border-bottom:1px solid var(--line-soft)}
  .lmbadge{flex:none; min-width:48px; text-align:center; font-size:11px; color:var(--ink-dim); border:1px solid var(--line); border-radius:8px; padding:2px 6px}
  .lmbadge.user{color:var(--accent); border-color:var(--deep)}
  .lmbadge.hidden{color:var(--blood-bright); border-color:var(--blood)}
  .lmarea{flex:none; min-width:64px; font-size:11px; color:var(--ink-dim); font-family:"Consolas",monospace}
  .lmlabel{flex:none; width:200px}
  .lmpath{flex:1; min-width:0; color:var(--ink-faint); font-size:11px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; font-family:"Consolas",monospace}
  .lmrow.sup .lmlabel,.lmrow.sup .lmpath{opacity:.5}
  .ipop-grid{display:grid; grid-template-columns:repeat(6,38px); gap:4px}
  .ipop-cell{display:flex; flex-direction:column; align-items:center; justify-content:center; gap:3px; width:38px; height:40px; border:1px solid transparent; border-radius:3px; cursor:pointer; color:var(--ink)}
  .ipop-cell:hover{border-color:var(--accent); background:var(--bg)}
  .ipop-cell.sel{border-color:var(--bright); background:var(--bg)}
  .ipop-cell svg{width:20px; height:20px; display:block}
  .ipop-cell .cn{font-size:7px; line-height:1; color:var(--ink-faint); max-width:36px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .delbtn:hover{border-color:var(--blood-bright)}
  .addbtn{font-family:inherit; font-size:11px; color:var(--bright); background:transparent; border:1px dashed var(--deep); border-radius:3px; padding:8px 14px; cursor:pointer; width:100%; margin-top:4px}
  .addbtn:hover{background:rgba(98,223,189,.07)}

  /* ── dashboard nav list ── */
  .navrow{display:flex; align-items:center; gap:12px; padding:9px 12px; border:1px solid var(--line-soft); border-radius:3px; margin-bottom:6px; background:var(--panel); cursor:pointer}
  .navrow:hover{border-color:var(--deep)}
  .navrow.sel{border-color:var(--accent); background:rgba(98,223,189,.07)}
  .navbtn{width:18px; height:18px; flex:none; border:1px solid var(--ink-faint); border-radius:50%; display:flex; align-items:center; justify-content:center; font-size:11px; color:#120d06; line-height:1}
  .navrow:not(.sel) .navbtn{color:var(--ink-faint)}
  .navname{flex:1; min-width:0; color:var(--ink); overflow:hidden; text-overflow:ellipsis; white-space:nowrap; font-family:inherit; font-size:14px}
  .navrow.sel .navname{color:var(--bright)}
  .navtag{font-size:11px; color:var(--ink-faint); border:1px solid var(--line-soft); border-radius:10px; padding:2px 8px; flex:none}
  .navdist{font-family:inherit; color:var(--ink-dim); font-size:13px; min-width:48px; text-align:right; flex:none}
  #mechanicCards{display:contents}
  #mechanicCards>*,#mechanicOptions{grid-column:1/-1; min-width:0}
  .card{min-width:0; border-color:var(--line-soft); padding:8px 12px 10px}
  .card h3{color:var(--ink); font-size:13px; font-weight:600; flex-wrap:wrap; margin:0 0 4px}
  .card h3 .tag,.row .rl small,.row .rl.hint-row,.hint-row,#ruleInfo,.drsum{font-size:12px; color:var(--ink-faint); font-weight:400}
  .row{max-width:680px; min-height:30px; padding:4px 0; gap:12px}
  .row .rl{font-size:13px}
  .row .rl small{margin-top:0; line-height:1.35}
  .row.hit{outline:1px solid var(--accent); outline-offset:2px}
  .chip,.addbtn,input[type=search]{font:inherit; font-size:12px; border:1px solid var(--line); border-radius:3px; padding:4px 10px}
  .chip{background:var(--panel2)}
  .chip.on{background:#243f38; color:var(--bright); border-color:var(--deep)}
  .addbtn{border-style:solid; background:var(--panel2); color:var(--ink)}
  #drPick,#drPick:hover,.addbtn:hover{background:var(--deep); color:#fff}
  .addbtn{padding:4px 10px!important}
  .controls{margin-bottom:8px; gap:6px}
  .grindnote small{display:block; font-size:inherit}
  /* The long first card sits beside the shorter ones instead of leaving a hole. */
  [data-view=settings] .card:first-child,[data-view=value] .card:nth-child(2){grid-row:span 3}
  .numin{border-radius:3px; padding:3px 7px; color-scheme:dark}
  button{cursor:pointer}
  button:hover{filter:brightness(1.14)}
  :focus-visible,.sw:has(:focus-visible){outline:2px solid var(--accent); outline-offset:1px}
  .tab:focus-visible{outline-offset:-2px}
  .sw,.stylerow .sw{width:30px; height:16px}
  .sw .knob,.stylerow .sw .knob{top:3px; left:3px; width:10px; height:10px; background:#aeb6c3}
  .sw input:checked ~ .knob,.stylerow .sw input:checked ~ .knob{transform:translateX(14px); background:#0f1f1a; box-shadow:none}
  .sw input:checked ~ .track{background:var(--accent)}
  .sw .track{background:#3a414d; border-color:#6b7483}
  .sw input:disabled ~ span{opacity:.4}
  .sw input{width:100%; height:100%; margin:0; z-index:1; cursor:pointer}
  .saved{position:fixed; right:14px; bottom:12px; z-index:30; padding:4px 10px; border:1px solid var(--deep); border-radius:3px;
    background:var(--panel2); font-size:12px; pointer-events:none}
  .vital .vlabel,.area-chip{ font-size:12px;}
  .sect{font-size:11px; color:var(--ink-faint); font-weight:600; margin:14px 0 6px}
  .tally .t .n{color:var(--ink)}
  .bar{height:6px; border:0; background:var(--line); border-radius:4px}
  .bar.hp>i{background:var(--blood-bright)}
  .bar.es>i{background:#61d6ed}
  .bar.mana>i{background:var(--magic)}

  button:disabled{opacity:.55; cursor:default}
  #ruleSearch{flex:1; min-width:150px}
  #ruleInfo{margin:0 0 12px}
  .drrow{margin:0; background:none; border:0; border-top:1px solid var(--line-soft); padding:3px 0}
  .drhead{gap:10px; min-height:24px}
  .drhead:hover .drnm{color:var(--bright)}
  .drcaret,.drhead button{font:inherit; background:none; border:0; padding:3px; color:var(--ink-faint)}
  .drhead .ordbtn{font-size:11px}
  .drhead .dr-del:hover{color:var(--blood-bright)}
  .drnm{width:26%; font-size:13px; font-weight:500}
  .drswatch,.drswatch svg{width:16px; height:16px}
  .filtered .drord,#mobileNav,#stats{display:none}
  .drbody,.card{overflow-wrap:anywhere}
  #atlasHlTable{container-type:inline-size}
  .atlasRule{display:grid;grid-template-columns:74px 48px 52px 1fr 54px 100px;gap:8px;align-items:center;padding:6px 9px}
  .atlasRule :is(input,[data-sort=trk],[data-sort=nav],[data-sort=arw]){justify-self:center;cursor:pointer}
  .atlasRule input{width:16px;height:16px;margin:0;accent-color:var(--bright)}
  .atlasRule .hlarw{accent-color:#e0b341}
  .atlasRule input:disabled{cursor:default}
  .atlasRule.hlrow:hover{background:var(--panel2)}
  @container (max-width:550px){
    .atlasRule{grid-template-columns:64px 42px 44px 1fr 46px;gap:4px;padding:7px 4px;font-size:12px}
    .atlasRule>:last-child{display:none}
  }
  .controls input,.drbody input,.row input,.row select{max-width:100%}
  .mechrow .top,.modedit,.lmrow{flex-wrap:wrap}
  .mechrow .top input.mname{min-width:90px}
  @media(max-width:1190px){
    .body{grid-template-columns:minmax(0,1fr)}
    #stats{display:block}
    aside{display:none}
    aside.open{display:block; position:fixed; right:0; top:40px; bottom:0; width:260px; z-index:20; border-left-color:var(--line)}
  }
  @media(max-width:640px){
    .shell{grid-template-columns:minmax(0,1fr)}
    nav,.area-chip,.drbadges,.pageTitle{display:none}
    #mobileNav{display:block; margin:8px 8px 0; padding:6px; font:inherit; font-weight:600;
      color:var(--ink); background:var(--panel2); border:1px solid var(--line); border-radius:3px}
    .view{padding:8px}
    .card{overflow-x:auto}
    .drhead{gap:6px}
    .drnm{flex:1; width:auto}
    .drsum{display:none}
    #ruleSearch{flex-basis:100%}
  }

</style>
</head>
<body>
<a id="updateBanner" href="#" target="_blank" rel="noopener" hidden
   style="display:none;align-items:center;gap:10px;padding:9px 16px;margin:0;background:#e0b341;color:#1a1400;font-weight:600;text-decoration:none">
  <span>&#x2B06; Update available</span><span id="updateMsg" style="font-weight:400"></span><span style="margin-left:auto;text-decoration:underline">Download &rarr;</span>
</a>
<div class="shell">
  <nav aria-label="Features">
    <div class="navfind"><input type="search" id="navSearch" placeholder="Search settings (Ctrl+F)" aria-label="Search features and settings"></div>
    <div id="navList"></div>
  </nav>
  <header>
    <h1 class="pageTitle">Display rules</h1>
    <div class="hgap"></div>
    <div class="area-chip" id="areaChip">— <b>·</b></div>
    <button id="stats" class="chip" aria-controls="session" aria-expanded="false">Session</button>
    <div class="conn" id="conn"><span class="dot"></span><span id="connTxt">offline</span></div>
  </header>

  <div class="body">
    <aside id="session">
      <h2>Character</h2>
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
          <span class="grindnote" style="margin-top:0">Show in-game HUD<small>small bottom-left; hidden over panels and Atlas</small></span>
          <label class="sw" title="Show in-game map grind HUD"><input type="checkbox" id="grindHudToggle" aria-label="Show in-game map grind HUD"><span class="track"></span><span class="knob"></span></label>
        </div>
        <div id="grindSummary" class="grindsum"></div>
        <div id="grindMaps" class="znotes grindlist" hidden></div>
        <div id="grindTop" class="znotes grindlist" hidden></div>
        <div class="grindnote">Priced ground loot seen in maps &mdash; priced ground-item entities observed on the ground, not stash delta or sold items. Leaving a map marks it left; returning resumes the same map; there is no completion signal. Excludes towns, hideouts and campaign. Off by default until live-validated.</div>
      </div>

      <div style="height:24px"></div>
    </aside>

    <main>
      <select id="mobileNav" aria-label="Dashboard page"></select>
      <section class="view" data-view="filters">
        <div class="panel-grid">
          <div class="card" id="mechanicOptions" hidden><h3>Overlay</h3>
            <div class="row" data-page="abyss" hidden><div class="rl">Remember Abyss markers<small>retain observed pits, cracks and depths entrances until leaving the area; display rules still apply</small></div>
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
          <div class="card" data-page="stash" hidden>
            <h3>Stash &amp; Inventory Value</h3>
            <div class="row"><div class="rl">Enabled<small>estimate the value of visible stash items and backpack contents</small></div>
              <label class="sw"><input type="checkbox" data-sv="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Value on each item</div><label class="sw"><input type="checkbox" data-sv="showSlotLabels"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Totals and top items</div><label class="sw"><input type="checkbox" data-sv="showPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Include inventory</div><label class="sw"><input type="checkbox" data-sv="includeInventory"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Minimum label value (Ex)</div><input class="numin" type="number" step="0.1" min="0" data-sv="minLabelEx"></div>
            <div class="row"><div class="rl">Highlight threshold (Ex)</div><input class="numin" type="number" step="1" min="0" data-sv="highlightMinEx"></div>
            <div class="row"><div class="rl">Top items</div><input class="numin" type="number" step="1" min="1" max="15" data-sv="topCount"></div>
            <div class="row"><div class="rl hint-row">Totals cover the visible items of the open tab. A partial read is marked in the panel. Click its title to collapse it.</div></div>
          </div>
          <div class="card" data-page="campaign" hidden>
            <h3>Campaign Auto-Radar</h3>
            <div class="row"><div class="rl">Automatic routes<small>includes room and community objectives; updates as targets are discovered</small></div><label class="sw"><input type="checkbox" data-ar="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Exits &amp; entrances</div><label class="sw"><input type="checkbox" data-ar="transitions"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Bosses</div><label class="sw"><input type="checkbox" data-ar="bosses"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Waypoints</div><label class="sw"><input type="checkbox" data-ar="waypoints"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Checkpoints</div><label class="sw"><input type="checkbox" data-ar="checkpoints"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Campaign rewards<small>passives, permanent bonuses and quest rewards</small></div><label class="sw"><input type="checkbox" data-ar="rewards"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Mechanics</div><label class="sw"><input type="checkbox" data-ar="mechanics"><span class="track"></span><span class="knob"></span></label></div>

            <div class="row"><div class="rl hint-row">Manual route choices remain available. F7 clears routes in the current instance; toggling Auto-Radar or Ritual grind again resumes discovery.</div></div>
          </div>
      <section data-page="expedition" hidden>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;gap:10px;flex-wrap:wrap">Expedition Explosive Planner
              <span class="tag" id="expStatus">no encounter</span>
              <span style="flex:1"></span>
              <button class="addbtn" id="expStart" style="width:auto;margin:0;padding:7px 14px">&#9654; Start Search</button>
              <button class="chip" id="expStop" style="padding:7px 12px" hidden>&#9632; Stop</button>
              <button class="chip" id="expClear" style="padding:7px 12px">&#10005; Clear</button>
            </h3>
            <div class="row"><div class="rl hint-row">Follow the numbered circles and avoid red X markers. Open Runeshape Combinations in a Grand Expedition to see the suggested row and its new runes. Check gold borders before rerolling.</div></div>
            <div id="expSummary" class="controls" style="margin:6px 0 10px;gap:10px;flex-wrap:wrap"></div>
            <div id="expStepsWrap" hidden>
              <div style="font-size:12px;opacity:.75;margin:6px 0 4px" id="expScoreHdr"></div>
              <div style="overflow-x:auto"><table id="expStepsTbl" style="width:100%;border-collapse:collapse;font-size:12px;font-family:monospace"></table></div>
            </div>
            <div id="expRemnantsWrap" hidden style="margin-top:10px">
              <div style="font-size:12px;opacity:.75;margin-bottom:4px">Detected Remnants in Area</div>
              <div id="expRemnantsList" style="display:grid;grid-template-columns:repeat(auto-fill,minmax(290px,1fr));gap:6px;font-size:11px"></div>
            </div>
          </div>

          <div class="card" style="grid-column:1/-1">
            <h3>Bricking / Danger Remnants <span class="tag">&middot; avoided by planner &amp; marked with a red X</span></h3>
            <div class="row"><div class="rl hint-row">Toggle mods that brick or threaten your build. Highlighted with a dot when present in your current Expedition.</div></div>
            <div id="expDangerChips" class="controls" style="flex-wrap:wrap;gap:6px;margin-top:6px"></div>
          </div>

          <div class="card">
            <h3>Overlay &amp; Explosives</h3>
            <div class="row"><div class="rl">Enable Expedition overlay</div>
              <label class="sw"><input type="checkbox" data-exp="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Planned explosive circles<small>purple blast rings for suggested placements</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="plannedCircleColor"><label class="sw"><input type="checkbox" data-exp="showPlannedCircles"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Placed explosive circles<small>live blast rings for charges you placed</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="placedCircleColor"><label class="sw"><input type="checkbox" data-exp="showPlacedCircles"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Merge overlapping circles<small>draw outer perimeter only</small></div>
              <label class="sw"><input type="checkbox" data-exp="mergeOverlappingCircles"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Pathing in 3D world<small>connect Detonator &rarr; #1 &rarr; #N</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="worldPathColor"><label class="sw"><input type="checkbox" data-exp="showPathInWorld"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Pathing on large map</div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="mapPathColor"><label class="sw"><input type="checkbox" data-exp="showPathOnMap"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Red X on bricking remnants<small>shows why the path curves away</small></div>
              <label class="sw"><input type="checkbox" data-exp="showWarningRemnants"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide A* nav lines in Grand Expeditions<small>keeps monolith reward values visible without path clutter</small></div>
              <label class="sw"><input type="checkbox" data-exp="hideNavPathsInExpedition"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Calculate path hotkey<small>starts the read-only explosive planner during an active Expedition</small></div>
              <select class="numin" style="width:100px" data-exps="calculateHotkey">
                <option value="None">None</option><option value="F1">F1</option><option value="F2">F2</option>
                <option value="F3">F3</option><option value="F4">F4</option><option value="F5">F5</option>
                <option value="Insert">Insert</option><option value="Home">Home</option><option value="End">End</option>
                <option value="PageUp">PageUp</option><option value="PageDown">PageDown</option><option value="Pause">Pause</option>
                <option value="Numpad0">Numpad0</option><option value="Numpad1">Numpad1</option><option value="Numpad2">Numpad2</option>
                <option value="Numpad3">Numpad3</option><option value="Numpad4">Numpad4</option><option value="Numpad5">Numpad5</option>
                <option value="Numpad6">Numpad6</option><option value="Numpad7">Numpad7</option><option value="Numpad8">Numpad8</option><option value="Numpad9">Numpad9</option>
              </select></div>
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

          <div class="card">
            <h3>Target Weights</h3>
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
              <span class="saved" id="savedMsgExp">&#10003; saved</span>
            </div>
          </div>

          <div class="card" style="grid-column:1/-1">
            <h3>Remnant Upside Modifiers <span class="tag">&middot; Multiplier &times; (1 + Increase) applied to same &amp; later explosives</span></h3>
            <div id="expUpsideTable" style="display:grid;grid-template-columns:repeat(auto-fill,minmax(260px,1fr));gap:8px;margin-top:6px"></div>
          </div>
        </div>
      </section>

          <div class="card" data-page="monolith" hidden>
            <h3>Monolith Rewards <span class="tag">&middot; expedition</span></h3>
            <div class="row"><div class="rl">Enabled<small>Read and price runeshape rewards using the recovered 1.0 rune layout. Unknown anchors produce no predictions.</small></div>
              <label class="sw"><input type="checkbox" data-mono="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Min value to show / auto-path<small>hide the monolith entirely (icon, panel, auto-nav) below this (Ex). 0 = show every monolith</small></div>
              <input class="numin" type="number" step="1" min="0" data-mono="minValueEx"></div>
            <div class="row"><div class="rl">Highlight threshold<small>green value tier at or above this (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-mono="highlightMinEx"></div>
            <div class="row"><div class="rl">Hide collected<small>drop monoliths whose reward was already claimed</small></div>
              <label class="sw"><input type="checkbox" data-mono="hideCollected"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show reward panel<small>the in-overlay nearby-monolith reward list</small></div>
              <label class="sw"><input type="checkbox" data-mono="showPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show map label<small>draw value + top reward at the icon</small></div>
              <label class="sw"><input type="checkbox" data-mono="showMapLabel"><span class="track"></span><span class="knob"></span></label></div>
          </div>


          <div class="card" data-page="exchange" hidden>
            <h3>Currency Exchange <span class="tag">&middot; Kalguur market</span></h3>
            <div class="row"><div class="rl">Enabled<small>show the compact live ladder/fill card while the exchange is open</small></div>
              <label class="sw"><input type="checkbox" data-ce="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Max rows<small>displayed ladder rows per side; fill and depth use the untrimmed ladder (up to 64 tiers)</small></div>
              <input class="numin" type="number" step="1" min="1" max="64" data-ce="maxRows"></div>
            <div class="row"><div class="rl hint-row">Shows the actual offered ladder and a whole-lot fill for the in-game I Have quantity. Reverse wanted rows are reference only and never executable. No direction is guessed; no manual pair/quantity input or fee/gold estimate is used.</div></div>
          </div>
          <div class="card" data-page="exchange" hidden>
            <h3>Exchange Guide <span class="tag">&middot; neutral live</span></h3>
            <div id="ceLive"><div class="hint-row">Open the Currency Exchange to inspect the live ladder, fill and depth.</div></div>
          </div>
          <div class="card" data-page="ritual" hidden>
            <h3>Ritual Reward Advisor <span class="tag">&middot; experimental &middot; read-only</span></h3>
            <div class="row"><div class="rl">Enabled<small>mark rewards to Take, Defer or Check on the open Favours page and show a tribute and reroll summary; cheap rewards stay unmarked</small></div>
              <label class="sw"><input type="checkbox" data-ra="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Tribute reserve<small>kept after buying and rerolling so a late Headhunter or Mageblood can still be deferred; ignored when no rerolls remain</small></div>
              <input class="numin" type="number" step="50" min="0" data-ra="reserveTribute"></div>
            <div class="row"><div class="rl">Good value per tribute (Ex)<small>minimum Exalted per tribute to Take</small></div>
              <input class="numin" type="number" step="0.001" min="0" data-ra="minValuePerTributeEx"></div>
            <div class="row"><div class="rl">Minimum unique value (Ex)<small>cheaper uniques get no price or label; Headhunter and Mageblood always show</small></div>
              <input class="numin" type="number" step="10" min="0" data-ra="minUniqueEx"></div>
            <div class="row"><div class="rl">Minimum value for other rewards (Ex)<small>per stack; cheaper rewards get no price or label</small></div>
              <input class="numin" type="number" step="5" min="0" data-ra="minValueEx"></div>
            <div class="row"><div class="rl">Valuable defer minimum (Ex)<small>defer unaffordable or preferred-reserve-blocked rewards at or above this value</small></div>
              <input class="numin" type="number" step="1" min="0" data-ra="valuableMinEx"></div>
            <div class="row"><div class="rl hint-row">Order: secure Headhunter or Mageblood, take or defer the marked rewards, then reroll while the reserve lasts. Clear all altars first. The advisor never sends game input. Missing prices, costs, quotes or rerolls show CHECK, and missing defer fees hint &ldquo;Open Defer to check fees&rdquo;.</div></div>
          </div>
          </div>
          <div class="card" id="ruleCard" style="grid-column:1/-1">
            <div class="controls">
              <input type="search" id="ruleSearch" aria-label="Search rules" placeholder="Search rules or metadata">
              <button class="chip" id="drAdd" disabled>+ Blank rule</button>
              <button class="chip" id="drPick" disabled>+ From game data</button>
            </div>
            <div id="ruleInfo"></div>
            <div id="drList"></div>
          </div>
          <div class="card" style="grid-column:1/-1">
            <h3 id="hiddenTitle">Hidden entities</h3>
            <div class="hint-row">Exclude matching metadata from the overlay, entity list and routes before rules run. Use * or ? as wildcards.</div>
            <div id="hideList" class="controls" style="margin:8px 0 14px"></div>
            <div class="controls" style="margin:0">
              <input type="search" id="hidePattern" placeholder="pattern or glob to hide (e.g. AbyssCrack, *Daemon*)">
              <button class="addbtn" id="hideAdd" style="width:auto;margin:0;padding:8px 16px">+ Hide</button>
            </div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsgF">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="landmarks" hidden>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3>Landmarks <span class="tag">&middot; curated map labels &mdash; view, fix, share</span></h3>
            <div class="row"><div class="rl hint-row">The built-in &ldquo;known&rdquo; map features (boss arenas, exits, loot, waypoints&hellip;), labelled per area. Rename a wrong label, add your own, or hide a bad entry. <b>Export</b> a corrected list to share or submit for baking into a release; <b>Import</b> to load one. (For how a tile <i>draws</i> — icon/color/hide — use a Tile rule on the Rules tab; this is just the labels.)</div></div>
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
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsgL">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="atlas" hidden>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;gap:10px">Atlas
              <span class="tag" id="atlasStatus">&mdash;</span>
              <span style="flex:1"></span>
              <button class="chip" id="atlasRefresh" title="Re-read the open Atlas">&#8635; Refresh</button>
              <button class="chip" id="atlasHelp" title="How it works" style="width:28px;padding:6px 0;text-align:center">?</button>
            </h3>

            <!-- help popover (collapsed by default) -->
            <div id="atlasHelpBox" hidden class="hint-row" style="margin:0 0 10px;padding:9px 11px;border:1px solid var(--line);border-radius:6px;line-height:1.6">
              Open the Atlas in-game, then <b>Refresh</b>. Each row is a map type or rolled content read from memory.
              Click a row to highlight matching maps. Route draws a path independently.
              Off-screen arrows can follow highlights or use the Arrow column. Switching modes keeps your custom list.
              Click any column header to sort.
              Hover a tile in-game + press <b>F10</b> to inspect it.
            </div>

            <!-- quick presets -->
            <div class="controls" id="atlasPresets" style="gap:6px;margin:0 0 8px;flex-wrap:wrap">
              <span class="hint-row" style="opacity:.7;margin-right:2px">Quick&nbsp;set:</span>
              <button class="chip" data-preset="castles">Castles</button>
              <button class="chip" data-preset="outposts">Outposts</button>
              <button class="chip" data-preset="citadels">&#9733; Citadels</button>
              <button class="chip" data-preset="deadly">&#9760; Deadly Boss</button>
              <button class="chip" data-preset="bosses">Bosses</button>
              <button class="chip" data-preset="towers">Towers</button>
              <button class="chip" data-preset="uniques">Uniques</button>
            </div>

            <!-- display options (#3 declutter / #5 content icons) — persisted via /api/settings -->
            <div class="controls" id="atlasOpts" style="gap:14px;margin:0 0 8px;flex-wrap:wrap;font-size:12px">
              <label title="Hide maps you've already completed (declutter)"><input type="checkbox" data-atset="atlasHideCompleted"> Hide completed</label>
              <label title="Hide maps you can run right now"><input type="checkbox" data-atset="atlasHideAccessible"> Hide accessible</label>
              <label title="Draw in-game content art above tracked + fogged maps"><input type="checkbox" data-atset="atlasShowContentIcons"> Content icons</label>
              <label title="Content icon size (px)">Icon size <input type="number" data-atset="atlasContentIconSize" min="12" max="64" step="1" style="width:56px"></label>
              <label title="Spacing of the directional arrows along routes">Route arrow spacing <input type="number" data-atset="atlasRouteArrowSpacing" min="1.5" max="18" step="0.5" style="width:56px"></label>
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
              <button class="chip" data-group="Kind">Kind</button>
              <button class="chip" data-group="Type">Type</button>
              <button class="chip" data-group="Content">Content</button>
              <button class="chip" data-group="Map">Map</button>
              <span style="flex:1"></span>
              <button class="chip" id="atlasHlSelOnly">Active only</button>
              <button class="chip" id="atlasHlClear">Clear all</button>
              <input type="search" id="atlasHlFilter" placeholder="search&hellip;" style="width:160px">
            </div>

            <div id="atlasHlTable" style="max-height:460px;overflow:auto;border:1px solid var(--line);border-radius:6px">
              <span class="hint-row" style="padding:8px;display:block">Open the Atlas in-game + Refresh to list filters.</span>
            </div>
          </div>

          <!-- #7 colour groups: a named set of map names that all draw in one ring/label colour. -->
          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;gap:10px">Map colour groups
              <span class="hint-row" style="opacity:.7;font-weight:400">recolour a whole category at once (Citadels, Halls, Uniques&hellip;)</span>
              <span style="flex:1"></span>
              <button class="chip" id="atlasGroupAdd">+ Add group</button>
            </h3>
            <div id="atlasGroups"></div>
          </div>
        </div>
        <span class="saved">&#10003; saved to config</span>
      </section>

      <section class="view" data-view="settings" hidden>
        <div class="panel-grid">
          <div class="card">
            <h3>Radar Display</h3>
            <div class="row"><div class="rl">Show terrain<small>walkable-terrain bitmap</small></div>
              <label class="sw"><input type="checkbox" data-set="showTerrain"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Distant entities<small>Read the sleeping entity map for far monsters, chests and Abyss markers (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="showDistantEntities"><span class="track"></span><span class="knob"></span></label></div>

            <div class="row"><div class="rl">Room landmarks<small>Discover campaign objectives from AreaGraph rooms (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="showRoomLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Community landmarks<small>additional area-scoped tile and live entity targets</small></div>
              <label class="sw"><input type="checkbox" data-set="showCommunityLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Auto-select community targets<small>on first area entry when category Auto-Radar is off</small></div>
              <label class="sw"><input type="checkbox" data-set="autoRouteCommunityLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Clean objective markers<small>prefer precise live targets, suppress duplicates and retire completed objectives</small></div>
              <label class="sw"><input type="checkbox" data-set="cleanObjectiveMarkers"><span class="track"></span><span class="knob"></span></label></div>


            <div class="row"><div class="rl">Show player blip<small>blue dot marking your own position</small></div>
              <label class="sw"><input type="checkbox" data-set="showPlayerBlip"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Open this window at start<small>on a monitor that does not hold the game; F12 always shows or hides it</small></div>
              <label class="sw"><input type="checkbox" data-set="guiOpenAtStart"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Always show overlay<small>draw even when PoE2 isn&rsquo;t focused (e.g. while changing settings here)</small></div>
              <label class="sw"><input type="checkbox" data-set="alwaysShowOverlay"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide junk entities<small>suppress cosmetic / FX / daemon dots</small></div>
              <label class="sw"><input type="checkbox" data-set="hideJunk"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Navigation paths<small>draw A&#42; routes to selected landmarks</small></div>
              <label class="sw"><input type="checkbox" data-set="showPath"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Partial navigation routes<small>stop at the closest reachable point if a full path is unavailable</small></div>
              <label class="sw"><input type="checkbox" data-set="allowPartialRoutes"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Curated landmark names<small>community labels (boss / reward / exits)</small></div>
              <label class="sw"><input type="checkbox" data-set="useCuratedLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Overlay FPS cap<small>lower = less load on the game; 60 is smooth for a radar (0 = auto, capped 60; 15&ndash;360 explicit)</small></div>
              <input class="numin" type="number" step="1" min="0" max="360" data-set="fpsCap"></div>
          </div>

          <div class="card">
            <h3>Monster HP Bars <span class="tag">&middot; by rarity</span></h3>
            <div class="row"><div class="rl hint-row">Toggle the bar on/off per rarity with the <b>On</b> checkbox &mdash; uncheck all to disable HP bars entirely, or leave only the rarities you want. The rest sets the bar <i>geometry</i> per rarity.</div></div>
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
            <div class="row"><div class="rl hint-row">Bar fill follows the monster icon color; set border color &amp; thickness per rarity (thickness 0 = no border). Offset Y negative = above the mob.</div></div>
          </div>
          <div class="card">
            <h3>Terrain <span class="tag">&middot; walkable overlay</span></h3>
            <div class="row"><div class="rl">Interior fill<small>wash over walkable cells</small></div>
              <span class="trow-ctl">
                <input type="color" class="i-color" data-tcolor="interiorColor">
                <input type="range" class="op" min="0" max="100" data-topacity="interiorOpacity">
                <span class="opv" data-topv="interiorOpacity">—</span></span></div>
            <div class="row"><div class="rl" style="color:var(--poi)">Wall edge<small>outlines around rooms</small></div>
              <span class="trow-ctl">
                <input type="color" class="i-color" data-tcolor="edgeColor">
                <input type="range" class="op" min="0" max="100" data-topacity="edgeOpacity">
                <span class="opv" data-topv="edgeOpacity">—</span></span></div>
            <div class="row"><div class="rl hint-row">Edits rebuild the terrain bitmap; use &ldquo;Show terrain&rdquo; above to hide it entirely.</div></div>
          </div>
          <div class="card">
            <h3>Map Calibration</h3>
            <div class="row"><div class="rl">Scale multiplier<small>projection scale of the map overlay</small></div>
              <input class="numin" type="number" step="0.01" data-set="scaleMul"></div>
            <div class="row"><div class="rl">Offset X</div><input class="numin" type="number" step="1" data-set="offX"></div>
            <div class="row"><div class="rl">Offset Y</div><input class="numin" type="number" step="1" data-set="offY"></div>
            <div class="row"><div class="rl hint-row">Adjust here &mdash; changes apply live (no in-game hotkeys).</div></div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsg">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="guidance" hidden>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3>Guided Play <span class="tag">&middot; opt-in &middot; display only</span></h3>
            <div class="row"><div class="rl">Guided Play<small>Show brief prompts near the top of the game screen. They never click or move for you.</small></div>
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
            <div class="row"><div class="rl">Valuable drops<small>Alert once per ground drop in a map.</small></div>
              <label class="sw"><input type="checkbox" data-gd="valuableDrops" aria-label="Valuable drop prompt"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Minimum drop value (ex)</div>
              <input class="numin" type="number" step="1" min="0" data-gd="lootMinEx" aria-label="Minimum drop value"></div>
            <div class="row"><div class="rl">Voice<small>Speak every prompt with the Windows voice, so you do not have to watch the screen.</small></div>
              <label class="sw"><input type="checkbox" data-gd="voice" aria-label="Speak prompts"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Voice volume (0-100)</div>
              <input class="numin" type="number" step="5" min="0" max="100" data-gd="voiceVolume" aria-label="Voice volume"></div>
            <div class="row"><div class="rl hint-row">Example &nbsp; <b>Ritual complete &middot; Follow the route to the next altar</b></div></div>
            <div style="margin-top:12px"><span class="saved" id="savedMsgGuidance">&#10003; saved to config</span></div>
          </div>
          <div class="card" style="grid-column:1/-1">
            <h3>Character <span class="tag">&middot; opt-in &middot; experimental &middot; display only</span></h3>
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
            <div class="row"><div class="rl hint-row">Speech uses the Voice switch and volume from Guided Play.</div></div>
            <div class="row"><div class="rl">Watched buffs<small>Click to remove. Up to 20.</small></div></div>
            <div class="chips" id="chWatch"></div>
            <div class="row"><div class="rl">Active buffs<small>Click to watch.</small></div></div>
            <div class="chips" id="chActive"></div>
            <div class="hint-row" id="chStatus"></div>
            <div style="margin-top:12px"><span class="saved">&#10003; saved to config</span></div>
          </div>
        </div>
      </section>

      <section class="view" data-view="value" hidden>
        <div class="panel-grid">
          <!-- Shared pricing config: applies to BOTH the ground overlay and the hover chip. -->
          <div class="card" style="grid-column:1/-1">
            <h3>General Pricing <span class="tag">&middot; poe.ninja</span></h3>
            <div class="row"><div class="rl hint-row">These apply to <b>everything priced</b> below &mdash; ground loot, hover, monolith &amp; ritual rewards. Prices come from poe.ninja for the detected league, cached for 2 hours and refreshed in the background.</div></div>
            <div class="row"><div class="rl">Price league<small>leave blank to auto-detect your league (HC/SC/Standard) from the game</small></div>
              <input class="numin" type="text" id="giLeague" data-gi="league" placeholder="auto-detect" style="width:200px"></div>
            <div class="row"><div class="rl">Low-listing warning<small>flag a price backed by fewer than N live listings with a &ldquo;?&rdquo; (possible mislisting). 0 = never flag</small></div>
              <input class="numin" type="number" step="1" min="0" data-gi="minQuantity"></div>
            <div class="row"><div class="rl hint-row">Pricing status: <span id="priceStatus" style="color:var(--ink-dim)">&mdash;</span></div></div>
          </div>

          <!-- Ground loot value labels. -->
          <div class="card">
            <h3>Ground Loot</h3>
            <div class="row"><div class="rl">Show ground loot value<small>draw a value label over dropped items on the map</small></div>
              <label class="sw"><input type="checkbox" data-gi="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl hint-row">Show a label for these categories:</div></div>
            <div class="chips" id="giCats">
              <span class="chip" data-gicat="Uniques">Uniques</span>
              <span class="chip" data-gicat="Currency">Currency</span>
              <span class="chip" data-gicat="Forgemarks">Forgemarks</span>
              <span class="chip" data-gicat="Runes">Runes</span>
              <span class="chip" data-gicat="SoulCores">Soul Cores</span>
              <span class="chip" data-gicat="UncutGems">Uncut Gems</span>
              <span class="chip" data-gicat="Essences">Essences</span>
              <span class="chip" data-gicat="Fragments">Fragments</span>
              <span class="chip" data-gicat="Tablets">Tablets</span>
              <span class="chip" data-gicat="Delirium">Delirium</span>
              <span class="chip" data-gicat="Idols">Idols</span>
              <span class="chip" data-gicat="Abyss">Abyss</span>
              <span class="chip" data-gicat="Ritual">Ritual</span>
              <span class="chip" data-gicat="Breach">Breach</span>
              <span class="chip" data-gicat="Expedition">Expedition</span>
            </div>
            <div class="row"><div class="rl hint-row">Minimum value to show, per bucket (Ex) &mdash; drops below the floor are hidden:</div></div>
            <div class="row"><div class="rl">Uniques min<small>hide uniques under this (Ex)</small></div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="uniqueMinEx"></div>
            <div class="row"><div class="rl">Currency min<small>hide currency under this (Ex)</small></div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="currencyMinEx"></div>
            <div class="row"><div class="rl">Other min<small>runes / essences / fragments / … (Ex)</small></div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="otherMinEx"></div>
            <div class="row"><div class="rl">Highlight threshold<small>border/emphasis at or above this value (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-gi="highlightMinEx"></div>
            <div class="row"><div class="rl">Currency-relative price colours<small>gray, green, yellow, cyan and magenta using Chaos and Divine exchange rates</small></div>
              <label class="sw"><input type="checkbox" data-gi="useCurrencyPriceTiers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl hint-row">Unidentified uniques reveal their NAME + value; everything else (identified uniques, currency, runes, essences, …) shows the value only.</div></div>
          </div>

          <!-- Hover price chip (any item UI). -->
          <div class="card">
            <h3>Vendor &amp; stash highlights</h3>
            <div class="row"><div class="rl">Enable item highlights<small>show matching item borders in vendor and stash grids</small></div>
              <label class="sw"><input type="checkbox" data-ih="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Vendor</div><label class="sw"><input type="checkbox" data-ih="highlightNpc"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Stash</div><label class="sw"><input type="checkbox" data-ih="highlightStash"><span class="track"></span><span class="knob"></span></label></div>
            <div id="ihRules"></div>
            <button type="button" class="chip" id="ihAdd">+ Add highlight rule</button>
          </div>
          <div class="card">
            <h3>Rare gear build fit</h3>
            <div class="row"><div class="rl">Show build fit on hover<small>estimate how well rolled affixes suit bundled community build profiles</small></div>
              <label class="sw"><input type="checkbox" data-rare="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Candidate score</div><input class="numin" type="number" min="1" max="30" step="0.5" data-rare="minScore"></div>
            <div class="row"><div class="rl">Flag high-level unidentified bases</div><label class="sw"><input type="checkbox" data-rare="unidTopBases"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Minimum item level</div><input class="numin" type="number" min="1" max="100" step="1" data-rare="unidMinItemLevel"></div>
          </div>
          <div class="card">
            <h3>On Hover</h3>
            <div class="row"><div class="rl">Show item value on hover<small>a price chip beside the game tooltip in inventory / stash / vendor / reward UIs</small></div>
              <label class="sw"><input type="checkbox" data-hv="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Price unique rolls<small>search the official trade site for similar listings when a unique you hover, or see in the Ritual shop, has rolls in the top 20% of their range; sends the item name and rolls to pathofexile.com, through a site API that GGG does not document for third-party tools</small></div>
              <label class="sw"><input type="checkbox" data-hv="rollPrices"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Skip cheap uniques (ex)<small>no search when the poe.ninja average is below this, unless at least two rolls are high and all rolls together reach 90%; 0 = search all</small></div>
              <input class="numin" type="number" step="1" min="0" data-hv="rollMinAverageEx"></div>
            <div class="row"><div class="rl">Gear inspection<small>Show item level, sockets and rolled explicit mods on hover (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-hv="showItemInspection"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Highlight threshold<small>emphasize the chip at or above this (stack) value (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-hv="highlightMinEx"></div>
            <div class="row"><div class="rl hint-row">Hovering is explicit intent, so this ignores the ground category toggles &amp; value floors &mdash; any priced item shows. Stacks show the per-unit price and the stack total.</div></div>
          </div>
          <div class="card" style="grid-column:1/-1" id="waystoneCard">
            <h3>Waystone &amp; Precursor Tablet Analyzer <span class="tag">&middot; experimental</span></h3>
            <div class="row"><div class="rl">Enabled<small>readable hover card beside the price chip, dashboard card and stash/vendor profile highlights. Experimental: identification uses the displayed base name; metadata awaits live validation.</small></div>
              <label class="sw"><input type="checkbox" data-wa="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Highlight stash matches</div><label class="sw"><input type="checkbox" data-wa="highlightStash"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Highlight vendor matches</div><label class="sw"><input type="checkbox" data-wa="highlightNpc"><span class="track"></span><span class="knob"></span></label></div>
            <div id="waHover" class="znotes" style="display:block;margin:10px 0 4px"></div>
            <div class="row"><div class="rl"><b>Visible stash / vendor matches</b><small>Profiles run on the existing item-panel scan and draw through the existing highlight pipeline.</small></div><span class="hint-row" id="waMatchInfo">&mdash;</span></div>
            <div id="waMatches"></div>
            <div class="row"><div class="rl"><b>Profiles</b><small>Kind Any/Waystone/Tablet &middot; min tier for Waystones &middot; type and min uses for Tablets &middot; mod groups: comma = OR, + = AND, avoided = NOT. Unknown fields and unreadable or incomplete mods fail closed.</small></div></div>
            <div id="waProfiles"></div>
            <button type="button" class="addbtn" id="waAddProfile">+ Add analyzer profile</button>
          </div>



        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsg2">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="console" hidden>
        <div class="logTools">
          <button class="chip" id="logCopy">Copy</button>
          <button class="chip" id="logClear">Clear</button>
          <span class="hint-row" id="logStatus" role="status"></span>
        </div>
        <div class="card" id="logLines" role="log" aria-label="Session output" tabindex="0"></div>
      </section>
    </main>
  </div>
</div>

<script>
const $ = s => document.querySelector(s);
const $$ = s => [...document.querySelectorAll(s)];
let state=null, zone=null, grind=null, grindCfg=null;
let activeTab='filters';
let atlasData=null, atlasView='region', atlasSel=new Set(), atlasHl=null, atlasNav=null, atlasArrow=null, atlasHlSelOnly=false, atlasGroup='all';

// Match names and metadata without splitting or reordering the saved rule list.
const mechanics={
  campaign:['Quest','Waypoint','Checkpoint','Transition','Campaign'], abyss:['Abyss'], battlefield:['Battlefield','Conqueror','Supplies','WarSpoils','WarProvisions'],
  breach:['Breach'], delirium:['Delirium','Affliction'], essence:['Essence'],
  expedition:['Expedition','Logbook','Remnant','Runeforge'], incursion:['Incursion','WaygateDevice','Vaal Ruins'],
  monolith:['Monolith'], ritual:['Ritual'], shrine:['Metadata/Shrines/','Shrine'], strongbox:['StrongBoxes','Strongbox']
};
// [id, title, icon path, selector of the page's master on/off setting]. One item = group heading.
const pages=[
  ['Radar'],
  ['filters','Display rules','M4 6h6m4 0h6M4 12h2m4 0h10M4 18h10m4 0h2M10 4v4M6 10v4m8 2v4'],
  ['campaign','Campaign','M4 20l5-8-3-5 5-4 8 3-5 5 5 7M3 20h3m11-2h4','[data-ar="enabled"]'],
  ['guidance','Guidance','M9 18h6m-5 3h4M12 2a7 7 0 0 0-4 12c1 1 1 2 1 4h6c0-2 0-3 1-4a7 7 0 0 0-4-12z','[data-gd="enabled"]'],
  ['landmarks','Landmarks','M5 21V4l7-1 7 3v10l-7-3-7 1'],
  ['atlas','Atlas','M2 5l7-3 6 3 7-3v17l-7 3-6-3-7 3zM9 2v17m6-14v17'],
  ['settings','Settings','M12 2l9 5v10l-9 5-9-5V7zM16 12a4 4 0 1 1-8 0 4 4 0 1 1 8 0'],
  ['console','Console','M2 4h20v16H2zM6 8l4 4-4 4m6 0h6'],
  ['Economy'],
  ['value','Item Value','M3 9l5-6h8l5 6-9 12zM3 9h18M8 9l4 12 4-12-4-6z'],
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
  $('#stats').onclick=()=>{
    const open=$('aside').classList.toggle('open');
    $('#stats').setAttribute('aria-expanded',open);
  };
  for(const input of $$('.row .sw input')){
    const name=input.closest('.row').querySelector('.rl')?.firstChild?.textContent;
    if(name) input.setAttribute('aria-label',name);
  }
  $('#lootToggle').onchange=()=>lootChip?.click();
  selectPage('filters','Display rules');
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
    .flatMap(el=>[...(el.matches('.row')?[el]:[]),...el.querySelectorAll('h3,.row')])
    .filter(el=>id!=='filters'||!el.closest('[data-page]'));
}
const rowMatches=(el,q)=>((el.matches('.row')?el.querySelector('.rl'):el)?.textContent||'').toLowerCase().includes(q);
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
    if(e.key==='Enter') shown()[0]?.click();
    else if(e.key==='ArrowDown'){ e.preventDefault(); shown()[0]?.focus(); }
    else if(e.key==='Escape'){ search.value=''; search.oninput(); }
  };
  $('#navList').onkeydown=e=>{
    if(e.key!=='ArrowDown'&&e.key!=='ArrowUp') return;
    const tabs=shown(), i=tabs.indexOf(e.target.closest('.navitem')?.querySelector('.tab'));
    if(i<0) return;
    e.preventDefault();
    (tabs[i+(e.key==='ArrowDown'?1:-1)]||(e.key==='ArrowUp'?search:tabs[i])).focus();
  };
  document.addEventListener('keydown',e=>{
    if(e.ctrlKey&&e.key.toLowerCase()==='f'&&search.offsetParent){ e.preventDefault(); search.focus(); search.select(); }
  });
}
/* Jump to the setting that made the search list this page. */
function showSearchHit(id,title){
  $$('.row.hit').forEach(r=>r.classList.remove('hit'));
  const q=$('#navSearch').value.trim().toLowerCase();
  if(!q||title.toLowerCase().includes(q)) return;
  const hit=pageRows(id).find(r=>rowMatches(r,q));
  hit?.classList.add('hit');
  hit?.scrollIntoView({block:'center'});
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
  $$('.view').forEach(v=>v.hidden=v.dataset.view!==view);
  $('.pageTitle').textContent=title;
  $('aside').classList.remove('open');
  $('#stats').setAttribute('aria-expanded','false');
  if(view==='filters'){
    const options=$('#mechanicOptions');
    $$('#mechanicOptions > .row:not(#lootRow)').forEach(row=>row.hidden=row.dataset.page!==id);
    lootChip=$('#giCats [data-gicat="'+(id==='essence'?'Essences':title)+'"]');
    $('#lootRow').hidden=!lootChip;
    syncLoot();
    options.hidden=!options.querySelector('.row:not([hidden])');
    $('#hiddenTitle').closest('.card').hidden=id!=='filters';
    $('#ruleCard').hidden=economyCard;
    $('#ruleSearch').value='';
    $('#drAdd').textContent=terms?'+ Draft rule':'+ Blank rule';
    $('#drPick').hidden=!!terms;
    $('#drAdd').title='Starts disabled. Check the match conditions before enabling.';
    $$('#mechanicCards > *').forEach(el=>el.hidden=el.dataset.page!==id);
    renderDrules();
  }
  $('.view:not([hidden])').scrollTop=0;
  showSearchHit(id,title);
  if(id==='settings'||id==='value'||id==='guidance'||economyCard||terms) loadSettings();
  if(id==='value') pollPrices();
  if(id==='value') pollWaystone();
  if(id==='landmarks') loadLandmarks();
  if(id==='atlas'){ if(!atlasData) loadAtlas(); else renderAtlas(); }
  if(id==='expedition') pollExpedition(true);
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

/* ── polling (left rail vitals/zone/census) ── */
async function getJSON(u){ const r=await fetch(u,{cache:'no-store'}); if(!r.ok) throw 0; return r.json(); }
function setConn(live){ $('#conn').classList.toggle('live',live); $('#connTxt').textContent = live?'live':'offline'; }

async function tick(){
  if(activeTab==='console') pollConsole();
  try{
    state = await getJSON('/state');
    setConn(true);
    try{ zone = await getJSON('/api/zone'); }catch(e){ zone=null; }
    try{ grind = await getJSON('/api/grind'); renderGrind(); }catch(e){}
    renderState();
    if(activeTab==='value'){ pollPrices(); pollWaystone(); }   // keep league/status + hovered waystone card live
    if(!settingsLoaded) loadSettings();
    if(activeTab==='expedition'||!expSettings) pollExpedition(false);
    pollAutoRadar();   // the in-game menu can change these too
    syncMasters();
    if(activeTab==='guidance') renderBuffs();
  }catch(e){ setConn(false); }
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

let autoRadarSave=Promise.resolve(), autoRadarPending=0, autoRadarPollAt=0;
function pollAutoRadar(){
  if(autoRadarPending||Date.now()<autoRadarPollAt) return;
  autoRadarPollAt=Date.now()+2000;
  getJSON('/api/settings').then(s=>renderAutoRadar(s.autoRadar)).catch(()=>{});
}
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
  $$('#giCats .chip').forEach(c=>c.classList.toggle('on', cats.has(c.dataset.gicat.toLowerCase())));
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
    c.classList.toggle('on');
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
function saveItemHighlights(){ if(ih) saveSetting('itemHighlight',ih); }
function renderItemHighlights(){
  if(!ih) return;
  $$('[data-ih]').forEach(el=>{el.checked=!!ih[el.dataset.ih];el.onchange=()=>{ih[el.dataset.ih]=el.checked;saveItemHighlights();};});
  const list=$('#ihRules'); if(!list) return;
  list.innerHTML=(ih.rules||[]).map((r,i)=>`<div class="mechrow" data-i="${i}">
    <div class="top"><label class="sw"><input type="checkbox" data-ihr="enabled"${r.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <input class="mname" data-ihr="name" value="${esc(r.name)}" aria-label="Rule name"><input type="color" data-ihr="color" value="${esc(r.color)}"><button type="button" class="chip ih-delete">×</button></div>
    <div class="row"><div class="rl">Panel / badge</div><select data-ihr="scope">${['Both','Npc','Stash'].map(s=>`<option${r.scope===s?' selected':''}>${s}</option>`).join('')}</select><input class="mname" data-ihr="badge" value="${esc(r.badge)}" aria-label="Badge"></div>
    <input class="matchin" data-ihr="itemTypes" value="${esc((r.itemTypes||[]).join(', '))}" placeholder="Item types, comma-separated (any if blank)">
    <input class="matchin" data-ihr="rarities" value="${esc((r.rarities||[]).join(', '))}" placeholder="Rarities (Normal, Magic, Rare, Unique)">
    <input class="matchin" data-ihr="modClauses" value="${esc((r.modClauses||[]).join(', '))}" placeholder="Mods: Life>=25+Resistance>=10, Spirit>=10">
    <div class="row"><div class="rl">Minimum sockets</div><input class="numin" type="number" min="0" max="6" data-ihr="minSockets" value="${r.minSockets||0}"></div>
    </div>`).join('');
  $$('#ihRules .mechrow').forEach(row=>{
    const r=ih.rules[+row.dataset.i];
    row.querySelectorAll('[data-ihr]').forEach(el=>el.onchange=()=>{
      const k=el.dataset.ihr;
      if(el.type==='checkbox') r[k]=el.checked;
      else if(el.type==='number') r[k]=Math.max(0,Math.min(6,parseInt(el.value,10)||0));
      else if(['itemTypes','rarities','modClauses'].includes(k)) r[k]=el.value.split(',').map(s=>s.trim()).filter(Boolean);
      else r[k]=el.value;
      saveItemHighlights();
    });
    row.querySelector('.ih-delete').onclick=()=>{ih.rules.splice(+row.dataset.i,1);renderItemHighlights();saveItemHighlights();};
  });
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
    hover.innerHTML='<span class="hint-row">Analyzer is off. Enable it above. Experimental: base-name identification awaits live validation.</span>';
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
  $$('[data-wa]').forEach(el=>{ el.checked=!!wa[el.dataset.wa]; });
  const host=$('#waProfiles'); if(!host) return;
  host.innerHTML = wa.profiles.length ? wa.profiles.map((p,i)=>`<div class="mechrow" data-wai="${i}">
    <div class="top">
      <label class="sw" title="enabled"><input type="checkbox" data-wap="enabled"${p.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <input class="mname" data-wap="name" value="${esc(p.name||'')}" placeholder="Profile name">
      <input class="mname" data-wap="badge" value="${esc(p.badge||'')}" placeholder="Badge" style="max-width:90px">
      <input type="color" data-wap="color" value="${esc(p.color||'#FFD926')}">
      <button type="button" class="chip wa-del" data-i="${i}" title="remove profile">×</button>
    </div>
    <div class="row"><div class="rl">Kind</div><select data-wap="kind" class="numin">${['Any','Waystone','Tablet'].map(k=>`<option${(p.kind||'Any')===k?' selected':''}>${k}</option>`).join('')}</select></div>
    <div class="row"><div class="rl">Min tier (Waystones)</div><input class="numin" type="number" min="0" max="16" data-wap="minTier" value="${p.minTier||0}"></div>
    <div class="row"><div class="rl">Tablet types (comma-separated)</div><input class="matchin" style="max-width:260px" data-wa-list="tabletTypes" value="${esc((p.tabletTypes||[]).join(', '))}" placeholder="Breach, Ritual, Overseer"></div>
    <div class="row"><div class="rl">Min uses (Tablets)</div><input class="numin" type="number" min="0" max="999" data-wap="minUses" value="${p.minUses||0}"></div>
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
function wireWaystone(){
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
  const line=(k,v)=>'<div class="kv" style="gap:8px;flex-wrap:wrap"><span>'+k+'</span><span>'+v+'</span></div>';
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
    let h='<div class="hint-row" style="margin:8px 0 2px">'+label+'</div>';
    for(const r of list)
      h+=line(esc((r.get||0)+':'+(r.give||0)),'stock '+num(r.stock)+' &middot; cum '+num(r.cum));
    return h;
  };
  html+=ladder(ec.offered,'Offered ladder (executable) — rate want:have');
  html+=ladder(ec.wanted,'Wanted reverse (reference only, not executable) — rate want:have');
  if(g&&g.history&&g.history.length){
    html+='<div class="hint-row" style="margin:8px 0 2px">Recent observations (UTC, newest first)</div>';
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
async function saveSetting(key,val){
  try{
    await fetch('/api/settings',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({[key]:val})});
    // Flash every on-page "saved" indicator (one per tab) — only the visible tab's is seen.
    $$('.saved').forEach(m=>{ m.classList.add('show'); clearTimeout(m._t); m._t=setTimeout(()=>m.classList.remove('show'),1100); });
  }catch(e){}
}
function wireSettings(){
  $$('[data-set]').forEach(el=>{
    const k=el.dataset.set;
    if(el.type==='checkbox') el.onchange=()=>saveSetting(k,el.checked);
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)) saveSetting(k,v); };
  });
}

/* ── icon / HP-bar / mechanics editors (nested objects: POST the whole {styles}/{hpBars}) ── */
let styles=null, hpBars=null, terrain=null;
const ICON_KEYS=[
  ['monsterNormal','Monster · Normal'],['monsterMagic','Monster · Magic'],
  ['monsterRare','Monster · Rare'],['monsterUnique','Monster · Unique'],
  ['player','Player'],['npc','NPC'],['chestRare','Chest · Rare'],
  ['chestUnique','Chest · Unique'],['chestMagic','Chest · Magic'],['chestNormal','Chest · Normal'],['transition','Transition'],
  ['poi','Point of Interest'],['landmark','Landmark']];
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
  return `<span class="iconpick" data-val="${esc(nm)}"><span class="ipreview" style="color:${color||'var(--ink)'}">`
    + iconSvg(nm,color) + `</span><span class="ipname">${esc(nm)}</span><span class="ipcar">▼</span></span>`;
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
    `<div class="ipop-cell${d.name.toLowerCase()===(current||'').toLowerCase()?' sel':''}" data-n="${esc(d.name)}" title="${esc(d.name)}">`
    + iconSvg(d.name) + `<span class="cn">${esc(d.name)}</span></div>`).join('')+'</div>';
  pop.querySelectorAll('.ipop-cell').forEach(c=>c.onclick=()=>{ pop.classList.remove('open'); cb(c.dataset.n); });
  pop.classList.add('open');
  const r=anchor.getBoundingClientRect(), pw=pop.offsetWidth, ph=pop.offsetHeight;
  let left=Math.min(r.left, innerWidth-8-pw), top=r.bottom+4;
  if(top+ph>innerHeight-8) top=Math.max(8, r.top-4-ph);
  pop.style.left=Math.max(8,left)+'px'; pop.style.top=top+'px';
}
const saveStyles=()=>{ if(styles) saveSetting('styles',styles); };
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

function iconRow(key,label,o){
  return `<div class="stylerow" data-k="${key}">
    <label class="sw"><input type="checkbox" class="i-en"${o.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
    <span class="nm">${label}</span>
    ${pickerHtml(o.shape,o.color)}
    <input type="color" class="i-color" value="${o.color||'#ffffff'}">
    <input type="range" class="op i-op" min="0" max="100" value="${pct(o.opacity)}">
    <span class="opv">${pct(o.opacity)}%</span>
    <input type="number" class="numin sz i-size" step="0.1" min="0.5" value="${o.size}">
  </div>`;
}
function renderIcons(){
  if(!styles){ $('#iconStyles').innerHTML=''; return; }
  $('#iconStyles').innerHTML=ICON_KEYS.map(([k,l])=>iconRow(k,l,styles[k]||{})).join('');
  $$('#iconStyles .stylerow').forEach(row=>{
    const o=styles[row.dataset.k]; if(!o) return;
    const pk=row.querySelector('.iconpick');
    row.querySelector('.i-en').onchange=e=>{ o.enabled=e.target.checked; saveStyles(); };
    pk.onclick=()=>openIconPicker(pk,o.shape,n=>{ o.shape=n; refreshPicker(pk,n,o.color); saveStyles(); });
    row.querySelector('.i-color').onchange=e=>{ o.color=e.target.value; refreshPicker(pk,o.shape,o.color); saveStyles(); };
    const op=row.querySelector('.i-op'), opv=row.querySelector('.opv');
    op.oninput=()=>{ opv.textContent=op.value+'%'; };
    op.onchange=()=>{ o.opacity=(+op.value)/100; saveStyles(); };
    row.querySelector('.i-size').onchange=e=>{ const v=parseFloat(e.target.value); if(!isNaN(v)){ o.size=v; saveStyles(); } };
  });
}

/* Entity categories a mechanic rule can be gated to (value = Poe2Live.EntityCategory name). Empty
   selection = applies to every category. Labels are friendlier than the raw enum names. */
const MECH_CATS=[['Monster','Monsters'],['Chest','Chests'],['Other','Misc / POI'],
  ['Object','Terrain'],['Npc','NPCs'],['Transition','Transitions']];
function mechRow(m,i){
  const cats=m.categories||[];
  return `<div class="mechrow" data-i="${i}">
    <div class="top">
      <label class="sw"><input type="checkbox" class="m-en"${m.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <input class="mname" placeholder="Name (e.g. Expedition)" value="${esc(m.name)}">
      <button class="delbtn m-del">Remove</button>
    </div>
    <input class="matchin m-match" placeholder="match terms, comma-separated (e.g. Strongbox, StrongBoxes)" value="${esc((m.match||[]).join(', '))}">
    <div class="mcats"><span class="mcats-lbl">Applies to</span>${MECH_CATS.map(([v,l])=>
      `<label class="catchip${cats.includes(v)?' on':''}"><input type="checkbox" class="m-cat" data-cat="${v}"${cats.includes(v)?' checked':''}>${l}</label>`).join('')}
      <span class="mcats-hint">${cats.length?'':'all types'}</span></div>
    <div class="ctl">
      ${pickerHtml(m.shape,m.color)}
      <input type="color" class="m-color" value="${m.color||'#ffffff'}">
      <input type="range" class="op m-op" min="0" max="100" value="${pct(m.opacity)}">
      <span class="opv">${pct(m.opacity)}%</span>
      <input type="number" class="numin sz m-size" step="0.1" min="0.5" value="${m.size}">
    </div>
  </div>`;
}
function renderMechanics(){
  if(!styles){ $('#mechList').innerHTML=''; return; }
  styles.mechanics=styles.mechanics||[];
  $('#mechList').innerHTML=styles.mechanics.map((m,i)=>mechRow(m,i)).join('');
  $$('#mechList .mechrow').forEach(row=>{
    const m=styles.mechanics[+row.dataset.i]; if(!m) return;
    const pk=row.querySelector('.iconpick');
    row.querySelector('.m-en').onchange=e=>{ m.enabled=e.target.checked; saveStyles(); };
    row.querySelector('.mname').onchange=e=>{ m.name=e.target.value; saveStyles(); };
    row.querySelector('.m-match').onchange=e=>{ m.match=e.target.value.split(',').map(s=>s.trim()).filter(Boolean); saveStyles(); };
    row.querySelectorAll('.m-cat').forEach(cb=>{ cb.onchange=()=>{
      m.categories=[...row.querySelectorAll('.m-cat:checked')].map(c=>c.dataset.cat);
      cb.closest('.catchip').classList.toggle('on',cb.checked);
      const h=row.querySelector('.mcats-hint'); if(h) h.textContent=m.categories.length?'':'all types';
      saveStyles(); }; });
    pk.onclick=()=>openIconPicker(pk,m.shape,n=>{ m.shape=n; refreshPicker(pk,n,m.color); saveStyles(); });
    row.querySelector('.m-color').onchange=e=>{ m.color=e.target.value; refreshPicker(pk,m.shape,m.color); saveStyles(); };
    const op=row.querySelector('.m-op'), opv=row.querySelector('.opv');
    op.oninput=()=>{ opv.textContent=op.value+'%'; };
    op.onchange=()=>{ m.opacity=(+op.value)/100; saveStyles(); };
    row.querySelector('.m-size').onchange=e=>{ const v=parseFloat(e.target.value); if(!isNaN(v)){ m.size=v; saveStyles(); } };
    row.querySelector('.m-del').onclick=()=>{ styles.mechanics.splice(+row.dataset.i,1); renderMechanics(); saveStyles(); };
  });
}
/* ── Rules tab: unified Display Rules + Hidden cull patterns ── */
let hidden=[], drules=[];
function flashF(){ const m=$('#savedMsgF'); if(!m) return; m.classList.add('show'); clearTimeout(m._t); m._t=setTimeout(()=>m.classList.remove('show'),1100); }
async function postHidden(body){ try{ await fetch('/api/hidden',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}); flashF(); }catch(e){} }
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
  const body=JSON.stringify({rules:drules});
  drSave=drSave.catch(()=>{}).then(()=>fetch('/api/display-rules',{method:'POST',headers:{'Content-Type':'application/json'},body}));
  try{await drSave;flashF();}catch(e){}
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
      <div class="top"><input class="mname dr-name" value="${esc(r.name)}" placeholder="rule name"></div>
      <input class="matchin dr-match" placeholder="match: metadata terms, comma-separated (blank = any)" value="${esc((r.match||[]).join(', '))}">
      ${modBuilderHtml(r)}
      <input class="matchin dr-mods" aria-label="Raw monster mod expression" placeholder="Raw mods: Fire+Projectiles (AND), ManaSiphon (OR)" value="${esc((r.mods||[]).join(', '))}">
      <div class="mcats"><span class="mcats-lbl">Type</span>${DR_CATS.map(c=>
        `<label class="catchip${cats.includes(c)?' on':''}"><input type="checkbox" class="dr-cat" data-cat="${c}"${cats.includes(c)?' checked':''}>${c}</label>`).join('')}</div>
      <div class="drconds">${DR_SELECTS.map(([f,l,o])=>drSel(f,l,o,r[f])).join('')}</div>
      <div class="ctl">
        <label class="drflag dr-hideflag" title="hide matching entities entirely"><input type="checkbox" class="dr-hide"${r.hide?' checked':''}> Hide</label>
        ${pickerHtml(r.shape,r.color)}
        <input type="color" class="dr-color" value="${r.color||'#ffffff'}">
        <input type="range" class="op dr-op" min="0" max="100" value="${pct(r.opacity)}"><span class="opv">${pct(r.opacity)}%</span>
        <input type="number" class="numin sz dr-size" step="0.1" min="0.5" value="${r.size}">
        <input class="mname dr-label" style="flex:1;min-width:70px" value="${esc(r.label||'')}" placeholder="label (optional)">
        <label class="drflag" title="qualify as an auto-path navigation target"><input type="checkbox" class="dr-nav"${r.navigable?' checked':''}> Auto-path</label>
      </div>
    </div>`:'';
  return `<div class="mechrow drrow${r.hide?' hideon':''}${open?' open':''}${r.enabled?'':' off'}" data-i="${i}">
    <div class="drhead">
      <label class="sw" title="enabled"><input type="checkbox" class="dr-en" aria-label="Enable ${esc(r.name||'rule')}"${r.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <button class="drcaret" aria-label="Edit rule" aria-expanded="${open}">${open?'▾':'▸'}</button>
      <span class="drswatch" style="color:${r.color||'#fff'}">${r.hide?'':iconSvg(r.shape,r.color)}</span>
      <span class="drnm">${esc(r.name||'(unnamed)')}</span>
      <span class="drsum">${drSummary(r)}</span>
      <span class="drbadges">${badges}</span>
      <span class="drord"><button class="ordbtn dr-up" title="higher precedence">▲</button><button class="ordbtn dr-dn" title="lower precedence">▼</button></span>
      <button class="delbtn dr-del" title="remove">✕</button>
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
    row.querySelector('.drcaret').onclick=()=>row.querySelector('.drhead').click();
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
  _pickEl=document.createElement('div'); _pickEl.id='pickPop';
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
  _pickEl.querySelector('.pickclose').onclick=()=>_pickEl.classList.remove('open');
  _pickEl.onclick=e=>{ if(e.target===_pickEl) _pickEl.classList.remove('open'); };
  _pickEl.querySelector('#pickSearch').oninput=e=>{ _pickQ=e.target.value.toLowerCase(); renderPick(); };
  _pickEl.querySelectorAll('.pickkinds .chip').forEach(c=>c.onclick=()=>{ _pickKind=c.dataset.k; _pickEl.querySelectorAll('.pickkinds .chip').forEach(x=>x.classList.toggle('on',x===c)); renderPick(); });
  return _pickEl;
}
async function openPicker(){
  const pop=ensurePick(); pop.classList.add('open');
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
    `<div class="pickrow" data-i="${i}"><span class="pickbadge ${it.kind}">${it.kind==='tile'?'TILE':it.kind==='mod'?'MOD':esc(it.cat)}</span>`
    +`<span class="picknm">${esc(it.name)}</span><span class="picksub">${esc(it.sub)}</span>`
    +(it.kind==='mod'?`<span class="pickcount">×${it.count}</span>`:'')
    +(it.rarity&&it.rarity!=='NonMonster'?`<span class="pickrar">${esc(it.rarity)}</span>`:'')+`</div>`).join('')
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
  _pickEl.classList.remove('open');
  const first=$('#drList .drrow'); if(first) first.scrollIntoView({block:'center'});
}
$('#drPick')?.addEventListener('click',openPicker);
function renderHidden(){
  $('#hideList').innerHTML = hidden.length ? hidden.map(p=>
    `<span class="chip on" data-p="${esc(p)}">${esc(p)} <b style="margin-left:5px;cursor:pointer">&#10005;</b></span>`).join('')
    : '<span style="color:var(--ink-faint);font-size:11px;font-style:italic">Nothing hidden.</span>';
  $$('#hideList .chip').forEach(c=>c.querySelector('b').onclick=()=>{ postHidden({remove:c.dataset.p}).then(loadFilters); });
}
$('#hideAdd').onclick=()=>{
  const p=$('#hidePattern').value.trim(); if(!p) return;
  $('#hidePattern').value='';
  postHidden({add:p}).then(loadFilters);
};
$('#hidePattern').onkeydown=e=>{ if(e.key==='Enter') $('#hideAdd').click(); };

/* ── Landmarks tab: view/edit the curated map-label table (baked + user overlay) + import/export ── */
let lmEntries=[], lmAreaOnly=true, lmQ='';
function flashL(){ const m=$('#savedMsgL'); if(!m) return; m.classList.add('show'); clearTimeout(m._t); m._t=setTimeout(()=>m.classList.remove('show'),1100); }
async function loadLandmarks(){
  try{ const r=await getJSON('/api/landmarks'); lmEntries=r.entries||[]; }catch(e){ lmEntries=[]; }
  const a=$('#lmArea'); if(a && !a.value) a.value=(state&&state.areaCode)||'';
  renderLandmarks();
}
async function postLandmarks(body){
  try{ const r=await fetch('/api/landmarks',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}); const j=await r.json(); if(j&&j.entries) lmEntries=j.entries; flashL(); }catch(e){}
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
    : `<div class="row"><div class="rl hint-row">No curated landmarks${lmAreaOnly?' for this area ('+esc(area||'—')+')':''}. Add one below${lmAreaOnly?', or turn off &ldquo;This area only&rdquo;':''}.</div></div>`;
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
  if(atlasGroupsData.length===0){ box.innerHTML='<span class="hint-row" style="opacity:.6">No groups. Maps in a group draw in its colour when tracked.</span>'; return; }
  box.innerHTML = atlasGroupsData.map((g,i)=>
    '<div style="display:grid;grid-template-columns:130px 44px 1fr 60px;gap:8px;align-items:start;padding:5px 0;border-bottom:1px solid var(--line)">'
    +'<input data-gi="'+i+'" data-gf="name" value="'+esc(g.name)+'" placeholder="group name" style="width:100%">'
    +'<input data-gi="'+i+'" data-gf="color" type="color" value="'+esc(g.color)+'" style="width:40px;height:28px;padding:0;border:none;background:none">'
    +'<textarea data-gi="'+i+'" data-gf="maps" rows="2" placeholder="one map name per line" style="width:100%;resize:vertical">'+esc((g.maps||[]).join('\n'))+'</textarea>'
    +'<button class="chip" data-gdel="'+i+'">Delete</button></div>'
  ).join('');
  box.querySelectorAll('[data-gf]').forEach(el=>{
    const i=+el.dataset.gi, f=el.dataset.gf;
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
  else st.textContent = nd.total+' nodes · '+nd.hasContent+' with content · '
        +(d.allKinds?.length||0)+' kind / '+(d.allTags?.length||0)+' content / '+(d.allMaps?.length||0)+' map filters';
  // Seed active rules from the overlay (once): tracked + arrow sets. Then render the filter table.
  if(atlasHl===null){ atlasHl=new Set((d.highlightTags||[]).map(t=>t.toLowerCase())); atlasNav=new Set((d.navTags||[]).map(t=>t.toLowerCase())); atlasArrow=new Set((d.arrowTags||[]).map(t=>t.toLowerCase())); }
  renderAtlasHighlight(d);
}
// Biome index → friendly-ish label (best-effort; index is the ground truth).
const BIOMES=['Grass','Sand','Swamp','Forest','Snow','Stone','Volcanic','Coast','Cave','Vaal','Water','Desert','Special'];
const biomeName=i=>(i>=0&&i<BIOMES.length)?BIOMES[i]:('biome '+i);

// Highlight-rule chips: one per distinct content tag on the atlas. Click to toggle → ONLY matching maps
// are drawn in-game. Active set is pushed to the overlay (persisted there).
// Classify a filter row into a category for the table (and grouping/colour).
function catContent(t){ const s=t.toLowerCase(); if(/not shown|\[dnt\]/.test(s))return'Hidden'; if(/boss/.test(s))return'Boss'; if(/influence/.test(s))return'Influence'; return'Mechanic'; }
function catMap(t){ const s=t.toLowerCase(); if(/citadel/.test(s))return'Citadel'; if(/tower/.test(s))return'Tower'; if(/temple/.test(s))return'Temple'; if(/vaal/.test(s))return'Vaal'; return'Map'; }
// Per-category colour (badge tint).
const CATCOL={Boss:'#e0533a',Mechanic:'#3ca0ff',Influence:'#a06cff',Hidden:'#ff5db1',Citadel:'#e0b341',Castle:'#ef8752','Usable Outpost':'#3dd68c','Player Hideout':'#ffd24d',Tower:'#2fb6a8',Temple:'#d98a2b',Vaal:'#c0395a',Unique:'#c678dd',Merchant:'#5aa9e6',Map:'#8a93a0',Type:'#d98a2b'};
function catBadge(cat){ const c=CATCOL[cat]||'#8a93a0'; return '<span style="display:inline-block;padding:1px 8px;border-radius:10px;font-size:11px;font-weight:600;background:'+c+'26;color:'+c+';border:1px solid '+c+'66">'+esc(cat)+'</span>'; }
// Build the unified filter list (content + map) with {title,count,cat,group}.
function atlasFilterRows(d){
  const rows=[];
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
  if(flt) rows=rows.filter(r=>r.title.toLowerCase().includes(flt)||r.cat.toLowerCase().includes(flt)||r.group.toLowerCase().includes(flt));
  if(atlasHlSelOnly) rows=rows.filter(r=>{const k=r.title.toLowerCase(); return atlasHl.has(k)||atlasNav.has(k)||arrows.has(k);});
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
  const sa=key=> atlasHlSort.key===key ? (atlasHlSort.dir<0?' ▼':' ▲') : '';
  let html='<div class="atlasRule" style="position:sticky;top:0;z-index:1;background:var(--panel);border-bottom:1px solid var(--line);font-weight:600;font-size:11px">'
    +'<span data-sort="trk" title="Ring matching maps">Highlight'+sa('trk')+'</span>'
    +'<span data-sort="nav" title="Draw routes">Route'+sa('nav')+'</span>'
    +'<span data-sort="arw" title="Point to off-screen maps">Arrow'+sa('arw')+'</span>'
    +'<span data-sort="title" style="cursor:pointer">Title'+sa('title')+'</span>'
    +'<span data-sort="count" style="cursor:pointer;text-align:right">Count'+sa('count')+'</span>'
    +'<span data-sort="cat" style="cursor:pointer">Category'+sa('cat')+'</span></div>';
  html+=rows.map(r=>{
    const key=r.title.toLowerCase(); const trk=atlasHl.has(key), nav=atlasNav.has(key), arw=arrows.has(key);
    const toggle=(name,on,cls,disabled=false)=>'<input type="checkbox" class="'+cls+'" aria-label="'+name+' '+esc(r.title)+'" title="'+(disabled?'Switch to Custom to edit arrows':name)+'"'+(on?' checked':'')+(disabled?' disabled':'')+'>';
    return '<div class="hlrow atlasRule" data-tag="'+esc(r.title)+'" style="cursor:pointer;border-bottom:1px solid var(--line)'+((trk||nav||arw)?';background:rgba(60,160,255,.14)':'')+'">'
      +toggle('Highlight',trk,'hltrk')+toggle('Route',nav,'hlnav')+toggle('Arrow',arw,'hlarw',mode!=='custom')
      +'<span title="'+esc(r.desc||r.title)+'">'+esc(r.title)+'</span>'
      +'<span class="amono" style="text-align:right">'+r.count+'</span>'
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
  if(keys.size===0){ box.innerHTML='<span class="hint-row" style="opacity:.6">No active rules &mdash; click a row or a Quick set.</span>'; return; }
  // Recover original-case titles from the data.
  const titleOf={}; (atlasData?atlasFilterRows(atlasData):[]).forEach(r=>titleOf[r.title.toLowerCase()]=r.title);
  const chip=k=>{ const t=titleOf[k]||k; const marks=(atlasHl.has(k)?'<span title="Highlight">&#9745;</span>':'')+(atlasNav.has(k)?'<span style="color:#3ddc97" title="Nav">&#8674;</span>':'')+(arrows.has(k)?'<span style="color:#e0b341" title="Arrow">&#10148;</span>':'');
    return '<span class="achip" data-k="'+esc(k)+'" style="display:inline-flex;align-items:center;gap:5px;padding:3px 7px;margin:0 5px 5px 0;border:1px solid var(--line);border-radius:12px;font-size:12px;background:rgba(60,160,255,.10)">'+marks+'<b>'+esc(t)+'</b><span class="achipx" data-k="'+esc(k)+'" style="cursor:pointer;opacity:.6;font-weight:700">&times;</span></span>'; };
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

// Live-nodes grid: each row is a real atlas node. Click a row to SELECT it → the overlay highlights
// it in-game (projection calibration loop). Selection is the set of element addresses.
function renderAtlasNodes(d, f){
  let list=d.nodeList||[];
  if(f) list=list.filter(n=> (''+n.id).includes(f) || biomeName(n.biome).toLowerCase().includes(f)
      || (n.map||'').toLowerCase().includes(f) || (n.hasContent&&'content'.includes(f))
      || (!n.visited&&'unvisited'.includes(f)) || ('biome '+n.biome).includes(f)
      || (n.tags||[]).some(t=>t.toLowerCase().includes(f)));   // match on map name + content names
  if(list.length===0){ $('#atlasList').innerHTML='<div class="hint-row">No live nodes (open the Atlas in-game, then Refresh).</div>'; return; }
  // Content nodes first (the interesting ones), then by tag count.
  list=list.slice().sort((a,b)=>((b.tags||[]).length)-((a.tags||[]).length));
  const head='<div class="arow ahead nrow"><span>Map</span><span>Content</span><span>Biome</span><span>Pos</span></div>';
  const body=list.slice(0,1200).map(n=>{
    const sel=atlasSel.has(n.el)?' sel':'';
    const hot=((n.map&&atlasHl.has(n.map.toLowerCase()))||(n.tags||[]).some(t=>atlasHl.has(t.toLowerCase())));
    const val=(n.tags&&n.tags.length)?' val':'';
    const content=(n.tags||[]).map(t=>'<span class="ntag tc">'+esc(t)+'</span>').join(' ')||'<span class="hint-row">—</span>';
    return '<div class="arow nrow'+val+sel+(hot?' sel':'')+'" data-el="'+esc(n.el)+'">'
      +'<span title="'+esc(n.map||'')+'">'+esc(n.map||'—')+(n.visited?' <span class="ntag tv">✓</span>':'')+'</span>'
      +'<span>'+content+'</span><span>'+esc(biomeName(n.biome))+'</span>'
      +'<span class="amono">('+n.x+','+n.y+')</span></div>';
  }).join('');
  $('#atlasList').innerHTML=head+body
    +'<div class="hint-row" style="margin-top:10px"><b>Click a node row to highlight it in-game</b> (drives the overlay’s atlas highlight — use it to confirm positions / calibrate). Click again to deselect. Showing '+Math.min(list.length,1200)+' of '+list.length+' nodes.</div>';
  $$('#atlasList .nrow[data-el]').forEach(row=>row.onclick=()=>{
    const el=row.dataset.el;
    if(atlasSel.has(el)) atlasSel.delete(el); else atlasSel.add(el);
    row.classList.toggle('sel',atlasSel.has(el));
    postAtlasSel();
  });
}
async function postAtlasSel(){ try{ await fetch('/api/atlas-select',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({els:[...atlasSel]})}); }catch(e){} }

$('#atlasRefresh')?.addEventListener('click',loadAtlas);
$('#atlasSearch')?.addEventListener('input',()=>{ if(atlasData) renderAtlas(); });
$$('#atlasViewCatalog,#atlasViewRegion,#atlasViewNodes').forEach(b=>b?.addEventListener('click',()=>{
  atlasView=b.dataset.view;
  $$('#atlasViewCatalog,#atlasViewRegion,#atlasViewNodes').forEach(x=>x.classList.toggle('on',x===b));
  renderAtlas();
}));

/* ── map/session grind tracker (Session aside, GET /api/grind) ── */
function fmtDur(ms){
  const s=Math.max(0, Math.floor((ms||0)/1000));
  const h=Math.floor(s/3600), m=Math.floor((s%3600)/60), sec=s%60;
  return h ? h+':'+String(m).padStart(2,'0')+':'+String(sec).padStart(2,'0') : m+':'+String(sec).padStart(2,'0');
}
function renderGrindCfg(){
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
  let s='';
  s+=kv('Maps visited', esc(String(g.visitedMaps||0)));
  if(g.active) s+=kv('Current map', esc(g.active.name)+' <span style="color:'+esc(g.active.color||'var(--accent)')+'">'+esc(fmtDur(g.active.durationMs))+'</span>');
  s+=kv('Map time', esc(fmtDur(g.mapMs)));
  s+=kv('Town / hideout', esc(fmtDur(g.townHideoutMs)));
  s+=kv('Overall', esc(fmtDur(g.overallMs)));
  s+=kv(g.totalLabel||'Priced ground loot seen', val(g.totalLoot||'—', g.totalLootColor));
  s+=kv('Ex/h map', esc(g.exPerHourMapText||'—'));
  s+=kv('Ex/h overall', esc(g.exPerHourOverallText||'—'));
  s+=kv('Last map', mapLabel(g.lastMap));
  s+=kv('Best map', mapLabel(g.bestMap));
  sum.innerHTML=s;

  const rows=(g.maps||[]).slice().reverse();
  mapsEl.hidden=rows.length===0;
  mapsEl.innerHTML=rows.map(m=>{
    const drops=(m.topDrops||[]).map(d=>'<div class="gd"><span>'+esc(d.name)+(d.stack>1?' ×'+esc(String(d.stack)):'')+'</span>'+val(d.value,d.color)+'</div>').join('');
    const state=m.active?(m.resumed?'active · resumed':'active'):(m.resumed?'resumed':'left');
    const stateTag=m.active?' · <span style="color:var(--accent)">'+esc(state)+'</span>':' · '+esc(state);
    return '<div class="grindrow"><div class="gn"><span>'+esc(m.name)+'</span>'+val(m.value,m.color)+'</div>'
      +'<div class="gm">'+esc(m.code)+' · lvl '+esc(String(m.level))+' · '+esc(fmtDur(m.durationMs))+' · '+esc(String(m.items||0))+' priced items'+stateTag+'</div>'+drops+'</div>';
  }).join('');

  const top=(g.topDrops||[]).map(d=>'<div class="gd"><span>'+esc(d.name)+(d.stack>1?' ×'+esc(String(d.stack)):'')+'</span>'+val(d.value,d.color)+'</div>').join('');
  topEl.hidden=!top;
  topEl.innerHTML=top ? '<div class="gm" style="color:var(--ink-dim);margin-bottom:3px">Top session drops</div>'+top : '';
}
function wireGrind(){
  const t=$('#grindToggle');
  if(t) t.addEventListener('change',()=>{ grindCfg=grindCfg||{}; grindCfg.enabled=t.checked; saveSetting('grind',grindCfg); });
  const h=$('#grindHudToggle');
  if(h) h.addEventListener('change',()=>{ grindCfg=grindCfg||{}; grindCfg.showHud=h.checked; saveSetting('grind',grindCfg); });
  const r=$('#grindReset');
  if(r) r.addEventListener('click',async()=>{
    try{ await fetch('/api/grind',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({action:'reset'})}); }catch(e){}
    try{ grind=await getJSON('/api/grind'); renderGrind(); }catch(e){}
  });
}

/* ── left rail ── */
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
  $('#areaChip').innerHTML = (areaName||s.areaCode||'—') + ' <b>·</b> ' + (s.inGame?'in game':'town/menu');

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

// Update banner: show a download link if a newer version exists on GitHub (best-effort).
async function checkVersion(){
  try{
    const v=await getJSON('/api/version');
    if(v && v.updateAvailable){
      const b=$('#updateBanner'); if(!b) return;
      const m=$('#updateMsg'); if(m) m.textContent=' — '+(v.latest||'')+' (you have v'+(v.current||'?')+')';
      b.href=v.url||'#'; b.hidden=false; b.style.display='flex';
    }
  }catch(e){}
}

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
    if(j && j.settings){ expSettings = j.settings; }
    const el=$('#savedMsgExp'); if(el){ el.classList.add('show'); clearTimeout(el._t); el._t=setTimeout(()=>el.classList.remove('show'),1400); }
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
function renderExpeditionControls(){
  if(!expSettings || !expData) return;
  $$('[data-exp]').forEach(el=>{ el.checked = !!expSettings[el.dataset.exp]; });
  $$('[data-expc]').forEach(el=>{ if(expSettings[el.dataset.expc]) el.value = expSettings[el.dataset.expc]; });
  $$('[data-expn]').forEach(el=>{ const v=expSettings[el.dataset.expn]; if(v!==undefined) el.value = v; });
  $$('[data-exps]').forEach(el=>{ const v=expSettings[el.dataset.exps]; if(v!==undefined) el.value = v; });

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
  else if(!d.hasEncounter) st.textContent = 'No expedition in area';
  else if(d.detonated) st.textContent = 'detonated';
  else st.textContent = (d.isLogbook ? 'Logbook · ' : 'Map · ') + d.searchState;

  const btnStart = $('#expStart'), btnStop = $('#expStop');
  if(btnStart){ btnStart.disabled = !!d.startBlockedReason; btnStart.title=d.startBlockedReason||''; }
  if(btnStop) btnStop.hidden = d.searchState !== 'searching';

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
  if(d.plan && d.plan.steps && d.plan.steps.length){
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
  $('#expReset')?.addEventListener('click',()=>saveExpedition({resetDefaults:true}).then(()=>pollExpedition(true)));
  $$('[data-exp]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.exp]=el.checked; saveExpedition(); }));
  $$('[data-expc]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.expc]=el.value; saveExpedition(); }));
  $$('[data-expn]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.expn]=parseFloat(el.value)||0; saveExpedition(); }));
  $$('[data-exps]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.exps]=el.value; saveExpedition(); }));
}

initNavigation();
wireSettings(); wireHpBars(); wireTerrain(); wireGround(); wireHover(); wireStashValue(); wireMono(); wireExchange(); wireRitualAdvisor(); wireExpedition(); wireGrind(); wireWaystone(); wireGuidance(); wireCharacter();
loadIcons().then(()=>{ loadSettings(); loadFilters(); }); // Rules is the default tab
tick(); setInterval(()=>{ if(!document.hidden) tick(); }, 1000); // idle while the window is hidden
checkVersion();
</script>
</body>
</html>
""";
}
