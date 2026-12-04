(() => {
  const labels = { overview:"Overview",performance:"Performance",modpacks:"Modpacks",mods:"Discover Mods",modmanager:"Mod Manager",versions:"Versions",instances:"My Instances",sync:"Folder Sync",settings:"Settings" };
  const pending = new Map();
  let requestCounter = 0;
  function showPage(name) {
    if (!labels[name]) return;
    document.querySelectorAll(".page").forEach(p => p.classList.toggle("active-page",p.id === "page-"+name));
    document.querySelectorAll(".nav-item[data-page]").forEach(b => b.classList.toggle("active",b.dataset.page === name));
    document.getElementById("current-section").textContent = labels[name];
    if (name === "versions") loadVersions();
    if (name === "instances" || name === "sync" || name === "mods" || name === "modmanager") loadInstances();
    if (name === "modmanager") loadManagedMods();
  }
  document.querySelectorAll("[data-page]").forEach(b => b.addEventListener("click",()=>showPage(b.dataset.page)));
  document.querySelectorAll("[data-go]").forEach(b => b.addEventListener("click",()=>showPage(b.dataset.go)));

  function invoke(action, parameters = {}) {
    return new Promise((resolve,reject) => {
      if (!window.chrome?.webview) { reject(new Error("The NEXUS desktop bridge is unavailable.")); return; }
      const id = String(++requestCounter);
      const timer = setTimeout(()=>{pending.delete(id);reject(new Error("The request timed out."));},20000);
      pending.set(id,{resolve,reject,timer});
      window.chrome.webview.postMessage({id,action,parameters});
    });
  }
  if (window.chrome?.webview) window.chrome.webview.addEventListener("message",event => {
    const message = event.data || {};
    const item = pending.get(String(message.id));
    if (!item) return;
    clearTimeout(item.timer); pending.delete(String(message.id));
    if (message.error) item.reject(new Error(message.error)); else item.resolve(message.data);
  });
  const escapeHtml = value => String(value ?? "").replace(/[&<>"']/g,c=>({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[c]));
  const setText = (id,text) => {const e=document.getElementById(id);if(e)e.textContent=text;};

  async function loadVersions() {
    setText("versions-status","Fetching official Mojang release manifest…");
    try {
      const result = await invoke("getVersions");
      const list = document.getElementById("versions-list");
      const filter = document.getElementById("mod-version");
      if(filter && filter.options.length === 1) result.versions.slice(0,100).forEach(v=>filter.add(new Option(v.id,v.id)));
      list.innerHTML = result.versions.slice(0,60).map(v=>'<div class="version-row"><div><strong>'+escapeHtml(v.id)+'</strong><small>Official release · '+escapeHtml(new Date(v.releasedAt).toLocaleDateString())+'</small></div><span class="coming-pill">RELEASE</span></div>').join("");
      setText("versions-status",result.versions.length+" official release versions available. Latest: "+result.latestRelease);
    } catch(e) {setText("versions-status","Could not load versions: "+e.message);}
  }
  document.getElementById("refresh-versions")?.addEventListener("click",loadVersions);

  async function searchMods() {
    const query=document.getElementById("mod-search").value;
    const version=document.getElementById("mod-version").value;
    const loader=document.getElementById("mod-loader").value;
    const results=document.getElementById("mod-results");
    setText("mod-status","Searching Modrinth…"); results.innerHTML="";
    try {
      const data=await invoke("searchMods",{query,version,loader});
      setText("mod-status",data.totalHits+" projects found · Showing "+data.hits.length+" results");
      results.innerHTML=data.hits.map(mod=>'<article class="mod-card">'+(mod.iconUrl?'<img class="mod-icon" src="'+escapeHtml(mod.iconUrl)+'" alt="">':'<div class="mod-icon mod-icon-empty">✳</div>')+'<div class="mod-copy"><strong>'+escapeHtml(mod.title)+'</strong><small>by '+escapeHtml(mod.author)+' · '+Number(mod.downloads).toLocaleString()+' downloads</small><p>'+escapeHtml(mod.description)+'</p><div class="mod-tags">'+(mod.categories||[]).slice(0,4).map(x=>'<span>'+escapeHtml(x)+'</span>').join("")+'</div></div><a class="mod-link" href="https://modrinth.com/mod/'+encodeURIComponent(mod.slug)+'" target="_blank" rel="noopener">View ↗</a><button class="secondary-button install-mod" data-project="'+escapeHtml(mod.projectId)+'">Install</button></article>').join("") || '<div class="tool-status">No mods matched those filters.</div>';
    } catch(e) {setText("mod-status","Search failed: "+e.message);}
  }
  document.getElementById("mod-search-button")?.addEventListener("click",searchMods);
  document.getElementById("mod-search")?.addEventListener("keydown",e=>{if(e.key==="Enter")searchMods();});
  document.getElementById("mod-results")?.addEventListener("click",async event=>{
    const button=event.target.closest(".install-mod");
    if(!button)return;
    const instanceId=document.getElementById("mod-instance").value;
    if(!instanceId){setText("mod-status","Choose a target instance first.");return;}
    button.disabled=true;button.textContent="Installing…";
    try{
      const result=await invoke("installMod",{projectId:button.dataset.project,instanceId});
      button.textContent="Installed";
      setText("mod-status","Installed "+result.installedFiles+" file(s) in "+result.instanceName+": "+result.installedProjects.join(", "));
    }catch(e){button.disabled=false;button.textContent="Retry";setText("mod-status","Install failed: "+e.message);}
  });

  async function loadInstances() {
    setText("instances-status","Loading your NEXUS instances…");
    try {
      const items=await invoke("getInstances");
      document.getElementById("instances-list").innerHTML=items.map(x=>'<div class="version-row"><div><strong>'+escapeHtml(x.name)+'</strong><small>Minecraft '+escapeHtml(x.minecraftVersion)+' · '+escapeHtml(x.loader)+'<br>'+escapeHtml(x.directory)+'</small></div><span class="coming-pill">LOCAL</span></div>').join("") || '<div class="tool-status">No instances yet. Create one above to get started.</div>';
      for(const id of ["sync-instance","mod-instance","manager-instance"]){
        const destination=document.getElementById(id);
      if(destination){const selected=destination.value;destination.innerHTML='<option value="">'+(id==="sync-instance"?"Choose destination instance":(id==="manager-instance"?"Choose instance":"Install target instance"))+'</option>'+items.map(x=>'<option value="'+escapeHtml(x.id)+'">'+escapeHtml(x.name)+' · '+escapeHtml(x.minecraftVersion)+' · '+escapeHtml(x.loader)+'</option>').join("");destination.value=selected;}
      }
      setText("instances-status",items.length+" isolated instance(s) found.");
    } catch(e) {setText("instances-status","Could not load instances: "+e.message);}
  }
  document.getElementById("refresh-instances")?.addEventListener("click",loadInstances);

  document.getElementById("use-default-folder")?.addEventListener("click",async()=>{
    try {const result=await invoke("getDefaultMinecraftDirectory");document.getElementById("sync-source").value=result.path;setText("sync-status","Default Minecraft folder located. Choose folders and preview.");}
    catch(e){setText("sync-status","Could not locate the default folder: "+e.message);}
  });
  let lastSyncPreview = null;
  document.getElementById("preview-sync")?.addEventListener("click",async()=>{
    const source=document.getElementById("sync-source").value.trim();
    const folders=[...document.querySelectorAll(".sync-checks input:checked")].map(x=>x.value);
    const output=document.getElementById("sync-preview");
    setText("sync-status","Scanning selected folders safely…");output.innerHTML="";
    try {
      const result=await invoke("previewSync",{source,folders});
      lastSyncPreview={source,folders:folders.slice(),totalFiles:result.totalFiles,totalBytes:result.totalBytes};
      output.innerHTML=result.folders.map(f=>'<div class="version-row"><div><strong>'+escapeHtml(f.name)+'</strong><small>'+Number(f.fileCount).toLocaleString()+' files · '+(f.totalBytes/1048576).toFixed(1)+' MB</small></div><span class="coming-pill">PREVIEW</span></div>').join("");
      setText("sync-status",result.totalFiles.toLocaleString()+" files · "+(result.totalBytes/1048576).toFixed(1)+" MB total. Preview only — no files were changed.");
    } catch(e){lastSyncPreview=null;setText("sync-status","Preview failed: "+e.message);}
  });
  document.getElementById("import-sync")?.addEventListener("click",async()=>{
    const destination=document.getElementById("sync-instance").value;
    if(!lastSyncPreview){setText("sync-status","Run a fresh preview before importing.");return;}
    if(!destination){setText("sync-status","Choose a destination instance first.");return;}
    const source=document.getElementById("sync-source").value.trim();
    const folders=[...document.querySelectorAll(".sync-checks input:checked")].map(x=>x.value);
    if(source!==lastSyncPreview.source||folders.join("|")!==lastSyncPreview.folders.join("|")){lastSyncPreview=null;setText("sync-status","The source or selection changed. Preview again before importing.");return;}
    const confirmed=window.confirm("Import "+lastSyncPreview.totalFiles+" files into the selected NEXUS instance? Existing files will never be overwritten. This cannot be automatically undone.");
    if(!confirmed)return;
    setText("sync-status","Importing files without overwriting existing files…");
    try{
      const result=await invoke("importSync",{source,instanceId:destination,folders});
      setText("sync-status","Import complete: "+result.copiedFiles+" copied, "+result.skippedExistingFiles+" existing files skipped · "+(result.copiedBytes/1048576).toFixed(1)+" MB copied.");
      lastSyncPreview=null;
    }catch(e){setText("sync-status","Import failed: "+e.message);}
  });

  async function loadManagedMods() {
    const instanceId=document.getElementById("manager-instance")?.value;
    const output=document.getElementById("managed-mods-list");
    if(!output)return;
    if(!instanceId){output.innerHTML="";setText("manager-status","Choose a NEXUS instance to inspect its mods.");return;}
    setText("manager-status","Loading mods…");output.innerHTML="";
    try{
      const data=await invoke("getManagedMods",{instanceId});
      const mods=data.mods||[];
      output.innerHTML=mods.map(mod=>'<div class="version-row"><div><strong>'+escapeHtml(mod.fileName)+'</strong><small>'+(mod.enabled?"Enabled":"Disabled")+' · '+(Number(mod.sizeBytes)/1048576).toFixed(2)+' MB</small></div><div class="mod-actions"><button class="secondary-button mod-toggle" data-file="'+escapeHtml(mod.fileName)+'" data-enabled="'+(!mod.enabled)+'">'+(mod.enabled?"Disable":"Enable")+'</button><button class="secondary-button mod-remove" data-file="'+escapeHtml(mod.fileName)+'">Remove</button></div></div>').join("") || '<div class="tool-status">No JAR mods found in this instance.</div>';
      setText("manager-status",mods.length+" mod file(s) in "+data.instanceName+".");
    }catch(e){setText("manager-status","Could not load mods: "+e.message);}
  }
  document.getElementById("manager-instance")?.addEventListener("change",loadManagedMods);
  document.getElementById("refresh-managed-mods")?.addEventListener("click",loadManagedMods);
  document.getElementById("managed-mods-list")?.addEventListener("click",async event=>{
    const toggle=event.target.closest(".mod-toggle");
    const remove=event.target.closest(".mod-remove");
    if(!toggle&&!remove)return;
    const instanceId=document.getElementById("manager-instance").value;
    const fileName=(toggle||remove).dataset.file;
    if(remove&&!window.confirm("Permanently remove "+fileName+" from this instance?"))return;
    const buttons=[...document.querySelectorAll("#managed-mods-list button")];
    buttons.forEach(button=>button.disabled=true);
    try{
      if(toggle){
        const enabled=toggle.dataset.enabled==="true";
        await invoke("setModEnabled",{instanceId,fileName,enabled});
        setText("manager-status",(enabled?"Enabled ":"Disabled ")+fileName+".");
      }else{
        await invoke("removeMod",{instanceId,fileName});
        setText("manager-status","Removed "+fileName+".");
      }
      await loadManagedMods();
    }catch(e){setText("manager-status","Mod operation failed: "+e.message);buttons.forEach(button=>button.disabled=false);}
  });

  document.getElementById("create-instance")?.addEventListener("click",async()=>{
    const name=document.getElementById("instance-name").value.trim();
    const version=document.getElementById("instance-version").value.trim();
    const loader=document.getElementById("instance-loader").value;
    if(!name||!version){setText("instances-status","Enter an instance name and Minecraft version first.");return;}
    setText("instances-status","Creating isolated instance…");
    try {const created=await invoke("createInstance",{name,version,loader});setText("instances-status","Created "+created.name+" successfully.");document.getElementById("instance-name").value="";await loadInstances();}
    catch(e){setText("instances-status","Could not create instance: "+e.message);}
  });
})();