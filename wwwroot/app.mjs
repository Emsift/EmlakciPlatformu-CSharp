
import {schemas,roles,types,transactions,statuses,phoneDigits,formatPhone,maxBuildingFloors,landExcluded} from './model.mjs';
const $=(selector,root=document)=>root.querySelector(selector);
const main=$('#main'), dialog=$('#report');
const state={locations:{},notice:'',draft:null,customerOrigin:null};
const titles={team:'Danışman Hesapları',office:'İşyeri Tanımı',customers:'Müşteri Tanımı',properties:'Emlak Tanımı',search:'Emlak Arama'};
const descriptions={office:'İşletme ve çıktı başlığı bilgilerini yönetin.',customers:'Müşteri kayıtlarını ve rollerini yönetin.',properties:'Kiralık ve satılık emlak portföyünü yönetin.',search:'Müşteri talebine uygun aktif emlakları bulun.'};
const icons={team:'♙',office:'▤',customers:'♙',properties:'⌂',search:'⌕'};
const esc=value=>String(value??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const money=price=>new Intl.NumberFormat('tr-TR',{style:'currency',currency:'TRY',maximumFractionDigits:2}).format(price);
const sorted=items=>[...items].sort((a,b)=>a.localeCompare(b,'tr'));
const account=()=>state.user?.role;
const route=()=>location.hash.slice(1).split('/');
const go=path=>{if(location.hash==='#'+path)render();else location.hash=path;};
const option=(value,label,current)=>'<option value="'+esc(value)+'"'+(String(value)===String(current)?' selected':'')+'>'+esc(label)+'</option>';
const options=(values,current,placeholder='Seçin')=>option('',placeholder,current)+values.map(v=>Array.isArray(v)?option(v[0],v[1],current):option(v,v,current)).join('');
const badge=s=>'<span class="badge '+(s==='Aktif'?'active':s==='Pasif'?'inactive':'closed')+'">'+esc(s)+'</span>';
function button(label,attrs='',style='secondary'){
 return '<button type="button" class="'+style+'" '+attrs+'>'+esc(label)+'</button>';
}
async function api(path,{method='GET',data,binary=false}={}){
 const response=await fetch('/api/'+path,{method,headers:{...(data?{'Content-Type':'application/json'}:{})},body:data?JSON.stringify(data):undefined});
 if(response.status===401&&state.user&&path!=='auth/logout')await signedOut();
 const payload=binary&&response.ok?await response.blob():await response.json().catch(()=>({message:response.status===401?"Devam etmek için giriş yapın.":response.status===403?"Bu işlem için yetkiniz yok.":"İşlem tamamlanamadı."}));
 if(!response.ok)throw Object.assign(new Error(payload.message||'Alanları kontrol edin.'),payload);
 return payload;
}
function note(text){
 state.notice=text;
 $('#announcer').textContent=text;
}
function layout(section,subtitle,content,action=''){
 const message=state.notice;
 state.notice='';
 main.innerHTML='<div class="page-head"><div><h1>'+titles[section]+'</h1><p>'+esc(subtitle)+'</p></div>'+action+'</div>'+
 (message?'<div class="notice" role="status">'+esc(message)+'</div>':'')+content;
}
function errorBox(text){return '<div class="notice error" role="alert">'+esc(text)+'</div>';}
function table(headers,rows,empty){
 if(!rows.length)return '<div class="empty"><span aria-hidden="true">⌂</span><p>'+esc(empty)+'</p></div>';
 return '<div class="table-scroll" tabindex="0" aria-label="Kayıt tablosu"><table><thead><tr>'+headers.map(h=>'<th scope="col">'+esc(h)+'</th>').join('')+
 '</tr></thead><tbody>'+rows.map(row=>'<tr>'+row.map(v=>'<td>'+v+'</td>').join('')+'</tr>').join('')+'</tbody></table></div>';
}
const ownerRole=operation=>operation==='Satılık'?'Satan':operation==='Kiralık'?'Kiraya Veren':'';
const eligibleOwners=(people,operation)=>people.filter(c=>c.status==='Aktif'&&c.roles.includes(ownerRole(operation)));
const personOption=c=>[c.id,c.first+' '+c.last+' · '+c.code];
const propertyStatuses=operation=>statuses.filter(x=>x!==(operation==='Satılık'?'Kiralandı':operation==='Kiralık'?'Satıldı':''));
function fieldHTML(f,value,record,people){
 const {id,label,kind,choices,min,max,step,digits}=f;
 const required=f.required||Boolean(f.requiredOnCreate&&!record.id);
 const req=required?' <span aria-hidden="true">*</span>':'';
 const desc=' aria-describedby="error-'+id+(id==='floor'?' floor-help':'')+'"';
 const requiredAttr=required?' required':'';
 const labelHTML='<label for="f-'+id+'">'+esc(label)+req+'</label>';
 const common=(f.lettersOnly?'data-person-name ':'')+(kind==='tel'?'data-phone ':'')+'id="f-'+id+'" name="'+id+'"'+desc+requiredAttr;
 let control;
 if(kind==='multi'){
  control='<fieldset id="f-'+id+'"'+desc+(required?' aria-required="true"':'')+' tabindex="-1"><legend>'+esc(label)+req+'</legend><div class="checks">'+
    choices.map(v=>'<label><input type="checkbox" name="'+id+'" value="'+esc(v)+'"'+(value?.includes(v)?' checked':'')+'> '+esc(v)+'</label>').join('')+'</div></fieldset>';
 }else if(kind==='check'){
  control='<label class="check-single"><input id="f-'+id+'" name="'+id+'" type="checkbox"'+(value?' checked':'')+'> '+esc(label)+'</label>';
 }else if(kind==='customer'){
  control=labelHTML+'<div class="customer-picker">'+
   '<input id="f-customer" type="text" role="combobox" aria-autocomplete="list" aria-expanded="false" aria-required="true" aria-controls="customer-options" aria-describedby="error-customer customer-matches" autocomplete="off" placeholder="Ad, soyad veya müşteri no">'+
   '<input type="hidden" name="customer">'+
   '<div class="customer-dropdown" hidden><ul id="customer-options" role="listbox" aria-label="Talep sahipleri"></ul>'+
   '<small id="customer-matches" role="status"></small></div></div>';
 }else if(['select','owner','place','closureCustomer'].includes(kind)){
  let values=choices,disabled=false;
  if(kind==='closureCustomer')values=[];
  if(kind==='owner'){values=eligibleOwners(people,record.transaction).map(personOption);disabled=!record.transaction;}
  if(id==='status'&&record.transaction)values=propertyStatuses(record.transaction);
  if(kind==='place'){
   const districts=state.locations[record.province];
   if(id==='province')values=sorted(Object.keys(state.locations));
   if(id==='district'){values=sorted(Object.keys(districts||{}));disabled=!record.province;}
   if(id==='neighborhood'){values=sorted(districts?.[record.district]||[]);disabled=!record.district;}
  }
  const inactive=kind==='owner'&&value&&!values.some(([id])=>String(id)===String(value));
  if(inactive&&record.id)values=[[value,'Mevcut sahip'],...values];
  control=labelHTML+'<select '+common+(disabled?' disabled':'')+'>'+options(values,value,disabled&&kind==='place'?(id==='district'?'Önce il seçin':'Önce ilçe seçin'):'Seçin')+'</select>';
  if(kind==='owner')control+='<button type="button" class="text-button" data-new-owner>Yeni Müşteri Ekle</button>';
 }else if(kind==='textarea'){
  control=labelHTML+'<textarea '+common+(max?' maxlength="'+max+'"':'')+' rows="3">'+esc(value)+'</textarea>';
 }else{
  const constraints=kind==='number'?(min!=null?' min="'+min+'"':'')+(max!=null?' max="'+max+'"':'')+' step="'+step+'"':
    kind==='tel'?' inputmode="numeric" autocomplete="tel-national" placeholder="000 000 00 00"':
    (max!=null?' maxlength="'+max+'"':'')+(digits?' inputmode="numeric"':'');
  control=labelHTML+'<input '+common+' type="'+kind+'" value="'+esc(kind==='tel'?formatPhone(value):value)+'"'+constraints+'>';
  if(id==='floor')control+='<small id="floor-help">Zemin kat için 0, bodrum için -1, -2 gibi değerler girin.</small>';
 }
 return '<div class="field '+(['multi','textarea','customer'].includes(kind)?'wide':'')+'" data-field="'+id+'">'+control+'<div class="field-error" id="error-'+id+'"></div></div>';
}
function formHTML(section,record={},people=[],actions=''){
 return '<form class="record-form" novalidate>'+schemas[section].map(([title,fields])=>
 '<section class="form-block"><h2>'+title+'</h2><div class="fields">'+fields.filter(f=>!(f.id==='status'&&!record.id))
 .map(f=>fieldHTML(f,record[f.id],record,people)).join('')+'</div></section>').join('')+'<div class="form-errors"></div><div class="form-actions">'+actions+'</div></form>';
}
function values(form,section){
 const fd=new FormData(form),data={};
 for(const f of schemas[section].flatMap(([,fields])=>fields)){
  data[f.id]=f.kind==='multi'?fd.getAll(f.id):f.kind==='check'?fd.has(f.id):fd.get(f.id)||'';
  if(f.kind==='tel')data[f.id]=phoneDigits(data[f.id]);
 }
 return data;
}
function clearErrors(form){
 form.querySelectorAll('[aria-invalid]').forEach(el=>el.removeAttribute('aria-invalid'));
 form.querySelectorAll('.field-error,.form-errors').forEach(el=>el.replaceChildren());
}
function showErrors(form,error,section){
 clearErrors(form);
 let focus;
 for(const [id,text] of Object.entries(error.errors||{})){
  const field=$('#f-'+id,form), msg=$('#error-'+id,form);
  if(!field||!msg)continue;
  msg.textContent=text;
  field.setAttribute('aria-invalid','true');
  focus??=field;
 }
 const panel=$('.form-errors',form);
 if(!error.errors)panel.innerHTML=errorBox(error.message);
 if(error.duplicate&&section==='customers'){
  panel.innerHTML=button('Mevcut müşteriyi aç','data-duplicate','secondary');
  $('[data-duplicate]',panel).onclick=()=>go('customers/'+error.duplicate);
 }
 if(focus){$('#announcer').textContent='Formdaki işaretli alanları kontrol edin.';focus.focus();}
}
function bindPlaces(form){
 const province=$('[name=province]',form), district=$('[name=district]',form), neighborhood=$('[name=neighborhood]',form);
 if(!province||!district)return;
 const updateNeighborhood=()=>{
  if(!neighborhood)return;
  neighborhood.innerHTML=options(sorted(state.locations[province.value]?.[district.value]||[]),'',district.value?'Seçin':'Önce ilçe seçin');
  neighborhood.disabled=!district.value;
 };
 province.onchange=()=>{
  district.innerHTML=options(sorted(Object.keys(state.locations[province.value]||{})),'',province.value?'Seçin':'Önce il seçin');
  district.disabled=!province.value;
  updateNeighborhood();
 };
 district.onchange=updateNeighborhood;
}
function bindPersonNames(form){
 for(const input of form.querySelectorAll('[data-person-name]')){
  const clean=()=>{input.value=input.value.replace(/[^\p{L}\p{M} ]/gu,'');};
  input.addEventListener('input',event=>{if(!event.isComposing)clean();});
  input.addEventListener('compositionend',clean);
 }
}
function formatPhoneInput(input){
 const raw=input.value, caret=input.selectionStart??raw.length;
 const formatted=formatPhone(raw);
 if(raw===formatted)return;
 const digitCount=phoneDigits(raw.slice(0,caret)).length;
 const digits=[...formatted.matchAll(/\d/g)];
 const position=digitCount===0?0:digitCount>=digits.length?formatted.length:digits[digitCount-1].index+1;
 input.value=formatted;
 input.setSelectionRange(position,position);
}
function bindSubmit(form,section,action){
 bindPersonNames(form);
 bindPlaces(form);
 for(const input of form.querySelectorAll('[data-phone]'))
  input.addEventListener('input',()=>formatPhoneInput(input));
 form.onsubmit=async event=>{
  event.preventDefault();
  clearErrors(form);
  const submits=[...form.querySelectorAll('[type=submit]')];
  submits.forEach(el=>el.disabled=true);
  try{await action(values(form,section),event.submitter?.value);}
  catch(error){if(form.isConnected)showErrors(form,error,section);}
  finally{submits.forEach(el=>el.disabled=false);}
 };
}
const save='<button type="submit" class="primary">Kaydet</button>';
const cancel=button('Vazgeç','data-cancel');
function cancelTo(form,fn){$('[data-cancel]',form).onclick=fn;}
let version=0;
async function render(){
 const at=++version;
 if(!state.user)return;
 let [section,sub]=route();
 if(account()==='office'&&!Object.hasOwn(titles,section)){go('office');return;}
 if(account()==='advisor'&&!['customers','properties','search'].includes(section)){go('customers');return;}
 $('#account').textContent=state.user.name+' · '+(account()==='office'?'Emlak Yetkilisi':'Emlak Danışmanı');
 $('#nav').innerHTML=(account()==='office'?['office','team','customers','properties','search']:['customers','properties','search'])
  .map(key=>'<a href="#'+key+'"'+(key===section?' aria-current="page"':'')+'><span aria-hidden="true">'+icons[key]+'</span>'+titles[key]+'</a>').join('');
 main.innerHTML='<p class="loading" role="status">Yükleniyor…</p>';
 try{
  if(section==='team'){
   const people=await api('auth/team');
   if(at===version)drawTeam(people);
  }else if(section==='office'){
   const record=await api('office');
   if(at!==version)return;
   layout(section,descriptions[section],formHTML(section,record,[],save+cancel));
   const form=$('form',main);
   cancelTo(form,render);
   bindSubmit(form,section,async data=>{await api(section,{method:'POST',data});note('İşyeri bilgileri kaydedildi.');render();});
  }else if(section==='search'){
   const people=await api('customers');
   if(at===version)drawSearch(people);
  }else if(sub){
   const [record,people]=await Promise.all([sub==='new'?{}:api(section+'/'+sub),section==='properties'?api('customers'):[]]);
   if(at===version)drawRecord(section,sub,record,people);
  }else{
   const records=await api(section);
   if(at===version)drawList(section,records);
  }
 }catch(error){if(at===version)main.innerHTML=errorBox(error.message);}
}
function filterSelect(name,label,values){
 return '<label>'+label+'<select name="'+name+'">'+options(values,'','Tümü')+'</select></label>';
}
function drawList(section,records){
 const customers=section==='customers';
 const filters=customers?'<label class="query">Ad, soyad veya telefon<input name="q" type="search" placeholder="Ad soyad veya 000 000 00 00"></label>'+filterSelect('role','Müşteri rolü',roles):
 '<label class="query">Emlak No<input name="number" type="search" placeholder="EML-000001"></label>'+
 filterSelect('type','Emlak türü',types)+filterSelect('transaction','İşlem tipi',transactions)+filterSelect('status','Durum',statuses)+
 filterSelect('province','İl',sorted(Object.keys(state.locations)))+
 filterSelect('district','İlçe',[]);
 const title=customers?'Müşteri Listesi':'Emlak Listesi';
 layout(section,descriptions[section],'<section class="card list"><div class="list-head"><h2>'+title+'</h2><span class="count" aria-live="polite"></span></div>'+
 '<form class="filters">'+filters+'<button class="secondary" type="submit">Filtrele</button></form><div id="rows"></div></section>',
 button(customers?'Yeni Müşteri':'Yeni Emlak','data-create','primary'));
 const filtersForm=$('.filters',main), rows=$('#rows',main), count=$('.count',main);
 if(!customers){
  const province=filtersForm.elements.namedItem('province'), district=filtersForm.elements.namedItem('district');
  const syncDistrict=()=>{
   district.innerHTML=options(sorted(Object.keys(state.locations[province.value]||{})),'',province.value?'Tümü':'Önce il seçin');
   district.disabled=!province.value;
  };
  province.addEventListener('change',syncDistrict);
  syncDistrict();
 }
 function show(items){
  count.textContent=items.length+' kayıt';
  const headers=customers?['Müşteri No','Ad Soyad','Telefon','T.C. Kimlik No','Roller','Durum','İşlem']:
   ['Emlak No','Tür','İşlem Tipi','İl / İlçe','Fiyat / Kira','Sahip','Durum','İşlem'];
  rows.innerHTML=table(headers,items.map(r=>[
   '<span class="record-code">'+esc(r.code)+'</span>',
   ...(customers?[esc(r.first+' '+r.last),esc(formatPhone(r.mobile||r.home)),esc(r.national||'—'),esc(r.roles.join(', '))]:
    [esc(r.type),esc([r.province,r.district].filter(Boolean).join(' / ')),money(r.price),esc(r.ownerName)]),
   badge(r.status)+(!customers&&r.status==='Aktif'&&r.ownerInactive?'<div class="owner-inactive">Sahibi pasif · Aramada görünmüyor</div>':''),
   button('Güncelle','data-edit="'+r.id+'"')
  ]),customers?'Gösterilecek müşteri bulunamadı.':'Gösterilecek emlak bulunamadı.');
 }
 show(records);
 let timer, version=0;
 async function applyFilters(current){
  try{
   const items=await api(section+'?'+new URLSearchParams(new FormData(filtersForm)));
   if(current===version&&filtersForm.isConnected)show(items);
  }catch(error){
   if(current===version&&filtersForm.isConnected)rows.innerHTML=errorBox(error.message);
  }
 }
 filtersForm.onsubmit=e=>{
  e.preventDefault();
  clearTimeout(timer);
  applyFilters(++version);
 };
 if(customers){
  const query=filtersForm.elements.namedItem('q');
  query.addEventListener('input',()=>{
   if(/^[+\d ().-]+$/.test(query.value)&&/\d/.test(query.value))formatPhoneInput(query);
   clearTimeout(timer);
   const current=++version;
   timer=setTimeout(()=>{if(filtersForm.isConnected)applyFilters(current);},250);
  });
 }
 $('[data-create]',main).onclick=()=>{state.draft=null;state.customerOrigin=null;go(section+'/new');};
 rows.onclick=e=>{const id=e.target.closest('[data-edit]')?.dataset.edit;if(id)go(section+'/'+id);};
}
function drawRecord(section,sub,record,people){
 const customers=section==='customers', isNew=sub==='new';
 if(section==='properties'&&state.draft?.sub===sub){record={...record,...state.draft.data};state.draft=null;}
 const detail=customers?(isNew?'Yeni müşteri kaydı':'Müşteri kaydını güncelle'):(isNew?'Yeni emlak kaydı':'Emlak kaydını güncelle');
 const more=customers&&isNew?'<button type="submit" value="property" class="secondary">Kaydet ve Emlak Ekle</button>':'';
 const history=customers?record.history:record.closures;
 const historyPanel=history?.length?'<section class="card list"><h2>İşlem Geçmişi</h2>'+
  table([...(customers?['Emlak No']:[]),'Durum','Tarih','Alıcı / kiracı'],history.map(item=>[
   ...(customers?['<a href="#properties/'+esc(item.propertyId)+'">'+esc(item.code)+'</a>']:[]),
   badge(item.status),esc(item.date.split('-').reverse().join('.')),esc(item.customerName)
  ]),'')+'</section>':'';
 layout(section,detail,formHTML(section,record,people,save+more+cancel+
 (customers&&!isNew?button('Müşteriyi Sil','data-delete','danger'):''))
 + historyPanel
 + (customers&&!isNew?'<dialog id="delete-dialog"><h2>Müşteriyi sil</h2><p>Bağlantısı olmayan müşteri kaydı kalıcı olarak silinecek.</p><div class="form-actions">'+button('Vazgeç','data-no')+button('Sil','data-yes','danger')+'</div></dialog>':''));
 const form=$('form',main);
 cancelTo(form,()=>{
  if(customers&&state.customerOrigin){const origin=state.customerOrigin;state.customerOrigin=null;go('properties/'+origin);}
  else go(section);
 });
 if(!customers){
  const operation=document.getElementById('f-transaction');
  const owner=document.getElementById('f-owner');
  const status=document.getElementById('f-status');
  const type=form.elements.namedItem('type');
  const floor=form.elements.namedItem('floor');
  const floors=form.elements.namedItem('floors');
  const closureCustomer=form.elements.namedItem('closureCustomer');
  const closureDate=form.elements.namedItem('closureDate');
  const setVisible=(id,visible)=>{
   const field=$('[data-field="'+id+'"]',form);
   field.hidden=!visible;
   field.querySelectorAll('input,select').forEach(control=>{control.disabled=!visible;});
  };
  const syncType=()=>landExcluded.forEach(id=>setVisible(id,type.value!=='Arsa'));
  const syncClosure=()=>{
   const closing=['Satıldı','Kiralandı'].includes(status?.value);
   const newClosure=closing&&status.value!==record.status;
   const showClosure=closing&&(newClosure||record.closures?.at(-1)?.status!==status.value);
   const role=status?.value==='Satıldı'?'Alan (Alıcı)':'Kiralayan (Kiracı)';
   const current=closureCustomer.value;
   closureCustomer.innerHTML=options(people.filter(c=>c.status==='Aktif'&&String(c.id)!==owner.value&&c.roles.includes(role)).map(personOption),current);
   setVisible('closureCustomer',showClosure);
   setVisible('closureDate',showClosure);
   closureCustomer.required=closureDate.required=newClosure;
  };
  type.addEventListener('change',syncType);
  owner.addEventListener('change',syncClosure);
  status?.addEventListener('change',syncClosure);
  syncType();
  syncClosure();
  const syncFloorLimit=()=>{
   const total=floors.valueAsNumber;
   floor.max=Number.isInteger(total)&&total>=0&&total<=maxBuildingFloors?total:maxBuildingFloors;
  };
  floors.addEventListener('input',syncFloorLimit);
  syncFloorLimit();
  operation.onchange=()=>{
   const current=owner.value||record.owner;
   owner.innerHTML=options(eligibleOwners(people,operation.value).map(personOption),current);
   owner.disabled=!operation.value;
   if(status){
    const previous=status.value;
    const allowed=propertyStatuses(operation.value);
    status.innerHTML=options(allowed,allowed.includes(previous)?previous:'Aktif');
   }
   syncClosure();
  };
  $('[data-new-owner]',main).onclick=()=>{state.draft={sub,data:values(form,section)};state.customerOrigin=sub;go('customers/new');};
 }
 if(customers&&!isNew){
  const confirm=$('#delete-dialog');
  $('[data-delete]',form).onclick=()=>confirm.showModal();
  $('[data-no]',confirm).onclick=()=>confirm.close();
  $('[data-yes]',confirm).onclick=async e=>{
   e.target.disabled=true;
   try{await api(section+'/'+sub,{method:'DELETE'});note('Müşteri silindi.');confirm.close();go(section);}
   catch(error){confirm.close();showErrors(form,error,section);$('.form-errors',form).scrollIntoView({block:'nearest'});}
   finally{e.target.disabled=false;}
  };
 }
 bindSubmit(form,section,async (data,submit)=>{
  const saved=await api(section+(isNew?'':'/'+sub),{method:'POST',data});
  note((customers?'Müşteri':'Emlak')+(isNew?' kaydedildi':' güncellendi')+' ('+saved.code+').');
  if(customers&&state.customerOrigin){
   const origin=state.customerOrigin;state.customerOrigin=null;
   state.draft.data.owner=saved.id;go('properties/'+origin);
  }else if(customers&&submit==='property'){
   state.draft={sub:'new',data:{owner:saved.id,transaction:data.roles.includes('Kiraya Veren')&&!data.roles.includes('Satan')?'Kiralık':data.roles.includes('Satan')&&!data.roles.includes('Kiraya Veren')?'Satılık':''}};
   go('properties/new');
  }else go(section);
 });
}
function drawSearch(people){
 layout('search',descriptions.search,'<div class="search-grid">'+
  formHTML('search',{},people,'<button type="submit" class="primary">Ara</button>')+
  '<section class="card results"><div class="list-head"><div><h2>Arama Sonuçları</h2><span class="count" aria-live="polite"></span></div>'+
  '<label>Sıralama<select id="sort"><option value="">Kayıt sırası</option><option value="asc">Artan fiyat</option></select></label></div>'+
  '<div id="compare-results"></div><div id="search-rows" class="empty"><span aria-hidden="true">⌕</span><p>Sonuçları görmek için arama yapın.</p></div></section></div>');
 const form=$('form',main), rows=$('#search-rows'), sort=$('#sort');
 const customer=form.elements.namedItem('customer');
 const transaction=form.elements.namedItem('transaction');
 const customerFilter=$('#f-customer',form);
 const customerOptions=$('#customer-options',form);
 const customerDropdown=$('.customer-dropdown',form);
 const customerMatches=$('#customer-matches',form);
 const normalize=value=>String(value??'').toLocaleLowerCase('tr').normalize('NFD')
  .replace(/\p{M}/gu,'').replaceAll('ı','i');
 const candidates=people.filter(c=>c.status==='Aktif'&&c.roles.some(r=>r==='Alan (Alıcı)'||r==='Kiralayan (Kiracı)'))
  .sort((a,b)=>(a.first+' '+a.last).localeCompare(b.first+' '+b.last,'tr'))
  .map(c=>({option:personOption(c),text:normalize(c.first+' '+c.last+' '+c.code)}));
 let visibleCustomers=[];
 let activeCustomer=-1;
 function closeCustomers(){
  customerDropdown.hidden=true;
  customerFilter.setAttribute('aria-expanded','false');
  customerFilter.removeAttribute('aria-activedescendant');
  activeCustomer=-1;
 }
 function filterCustomers(){
  const query=customer.value?'':normalize(customerFilter.value).trim();
  const number=query.match(/^(?:mus[\s-]*)?(\d+)$/)?.[1];
  const words=query.split(/\s+/);
  const matches=candidates.filter(c=>number?c.option[0]===Number(number):words.every(word=>c.text.includes(word)));
  const limit=30;
  visibleCustomers=matches.slice(0,limit);
  activeCustomer=-1;
  customerOptions.innerHTML=visibleCustomers.map(({option:[id,label]},index)=>
   '<li role="option" id="customer-option-'+index+'" data-customer-index="'+index+'" aria-selected="'+(String(id)===customer.value)+'">'+esc(label)+'</li>').join('');
  customerMatches.textContent=matches.length>limit?
   `${matches.length} eşleşme var. Aramayı daraltın.`:matches.length?'':'Eşleşen müşteri yok.';
  customerDropdown.hidden=false;
  customerFilter.setAttribute('aria-expanded','true');
  customerFilter.removeAttribute('aria-activedescendant');
 }
 function chooseCustomer(index){
  const [id,label]=visibleCustomers[index].option;
  customer.value=String(id);
  customerFilter.value=label;
  customerFilter.removeAttribute('aria-invalid');
  $('#error-customer',form).textContent='';
  syncTransaction();
  clearResults();
  closeCustomers();
 }
 function syncTransaction(){
  const roles=people.find(person=>String(person.id)===customer.value)?.roles||[];
  const allowed=transactions.filter(type=>roles.includes(type==='Satılık'?'Alan (Alıcı)':'Kiralayan (Kiracı)'));
  const current=allowed.length===1?allowed[0]:transaction.value;
  transaction.innerHTML=allowed.length===1?option(current,current,current):options(allowed,current,allowed.length?'Seçin':'Önce müşteri seçin');
  transaction.disabled=!allowed.length;
 }
 customerFilter.addEventListener('focus',()=>{
  if(customer.value)customerFilter.select();
  filterCustomers();
 });
 customerFilter.addEventListener('click',()=>{if(customerDropdown.hidden)filterCustomers();});
 customerFilter.addEventListener('blur',closeCustomers);
 customerFilter.addEventListener('input',()=>{
  customer.value='';
  syncTransaction();
  filterCustomers();
 });
 customerOptions.addEventListener('mousedown',e=>e.preventDefault());
 customerOptions.addEventListener('click',e=>{
  const item=e.target.closest('[data-customer-index]');
  if(item)chooseCustomer(Number(item.dataset.customerIndex));
 });
 customerFilter.addEventListener('keydown',e=>{
  if(e.key==='Escape'&&!customerDropdown.hidden){
   e.preventDefault();
   closeCustomers();
  }else if(e.key==='ArrowDown'||e.key==='ArrowUp'){
   e.preventDefault();
   if(customerDropdown.hidden)filterCustomers();
   if(!visibleCustomers.length)return;
   const items=customerOptions.children;
   items[activeCustomer]?.classList.remove('highlighted');
   activeCustomer=activeCustomer<0?(e.key==='ArrowDown'?0:items.length-1):
    (activeCustomer+(e.key==='ArrowDown'?1:-1)+items.length)%items.length;
   const item=items[activeCustomer];
   item.classList.add('highlighted');
   customerFilter.setAttribute('aria-activedescendant',item.id);
   item.scrollIntoView({block:'nearest'});
  }else if(e.key==='Enter'&&!customerDropdown.hidden&&activeCustomer>=0){
   e.preventDefault();
   chooseCustomer(activeCustomer);
  }
 });
 syncTransaction();
 let result;
 let searchRevision=0;
 const selection=new Set();
 const comparison=$('#compare-results');
 const count=$('.count',main);
 const emptyResults=rows.innerHTML;
 function clearResults(){
  searchRevision++;
  result=undefined;
  selection.clear();
  comparison.innerHTML='';
  count.textContent='';
  rows.className='empty';
  rows.innerHTML=emptyResults;
 }
 form.addEventListener('input',clearResults);
 form.addEventListener('change',clearResults);
 function showComparison(){
  const items=result.results.filter(p=>selection.has(p.id));
  const names=items.map(p=>p.code+' · '+p.type);
  comparison.innerHTML=items.length<2?'':'<section class="comparison" aria-label="Seçilen emlakların karşılaştırması"><h3>Emlak Karşılaştırma</h3>'+
   table(['Özellik',...names],[
    ['Fiyat',...items.map(p=>esc(money(p.price)))],
    ['Net alan',...items.map(p=>esc(p.net+' m²'))],
    ['Oda',...items.map(p=>esc(p.rooms))],
    ['Konum',...items.map(p=>esc(p.district+' / '+p.neighborhood))],
    ['Kat',...items.map(p=>esc(p.floor+' / '+p.floors))],
    ['Isınma',...items.map(p=>esc(p.heating))]
   ],'')+'</section>';
 }
 function show(){
  if(!result)return;
  const items=[...result.results];
  if(sort.value==='asc')items.sort((a,b)=>a.price-b.price);
  count.textContent=items.length+' sonuç';
  rows.className='';
  rows.innerHTML=table(['Emlak No','Tür','Net m²','Oda','Kat','Isınma','İlçe','Fiyat','Emlak Sahibi','İşlem','Kıyasla'],
    items.map(p=>['<span class="record-code">'+esc(p.code)+'</span>',esc(p.type),esc(p.net),esc(p.rooms),esc(p.floor),esc(p.heating),
     esc(p.district),money(p.price),esc(p.ownerName),button('Yazdır','data-report="'+p.id+'"'),'<input type="checkbox" data-compare="'+p.id+'" aria-label="'+esc(p.code)+' emlağını karşılaştır"'+(selection.has(p.id)?' checked':'')+'>']),'Talebinize uygun emlak bulunamadı.');
  showComparison();
 }
 sort.onchange=show;
 rows.onchange=e=>{
  if(!result||!e.target.matches('[data-compare]'))return;
  const id=Number(e.target.dataset.compare);
  if(e.target.checked)selection.add(id);
  else selection.delete(id);
  showComparison();
 };
 bindSubmit(form,'search',async data=>{
  clearResults();
  const revision=searchRevision;
  try{
   const response=await api('search',{method:'POST',data});
   if(revision!==searchRevision||!form.isConnected)return;
   result=response;
   show();
  }catch(error){
   if(revision===searchRevision)throw error;
  }
 });
 rows.onclick=async e=>{
  const id=e.target.closest('[data-report]')?.dataset.report;
  if(!id||!result)return;
  const path='report/'+result.id+'/'+id;
  const revision=searchRevision;
  try{
   const report=await api(path);
   if(revision===searchRevision&&form.isConnected)openReport(path,report);
  }catch(error){
   if(revision===searchRevision&&form.isConnected)showErrors(form,error,'search');
  }
 };
}
function openReport(path,data){
 dialog.innerHTML='<article class="print-sheet"><header><h2>'+esc(data.name)+'</h2><p>'+esc(data.contact)+'</p><p>'+esc(data.address)+'</p></header>'+
 '<h3>Emlak Bilgi Formu</h3><dl>'+[['Tarih',data.date],['Talep sahibi',data.customer],['Emlak No',data.code],...data.entries]
 .filter(([,v])=>v).map(([label,value])=>'<dt>'+esc(label)+'</dt><dd>'+esc(value)+'</dd>').join('')+'</dl></article>'+
 (data.pdfShortened?'<p class="no-print">Tek sayfalık PDF çıktısında uzun metin kısaltılır.</p>':'')+
 '<div class="report-errors"></div><div class="form-actions no-print">'+button('Yazdır','data-print','primary')+button('PDF İndir','data-pdf')+button('Kapat','data-close')+'</div>';
 dialog.showModal();
 $('[data-print]',dialog).onclick=()=>window.print();
 $('[data-close]',dialog).onclick=()=>dialog.close();
 $('[data-pdf]',dialog).onclick=async e=>{
  e.target.disabled=true;
  try{
   const url=URL.createObjectURL(await api(path+'/pdf',{binary:true}));
   const link=document.createElement('a');
   link.href=url;link.download=data.code+'.pdf';link.click();
   setTimeout(()=>URL.revokeObjectURL(url),1000);
  }catch(error){$('.report-errors',dialog).innerHTML=errorBox(error.message);}
  finally{e.target.disabled=false;}
 };
}
function drawTeam(people){
 const fields='<section class="form-block"><h2>Danışman ekle</h2><div class="fields">'+
  '<label>Ad soyad<input name="name" data-person-name autocomplete="off" maxlength="100" required></label>'+
  '<label>E-posta<input name="email" type="email" autocomplete="off" maxlength="160" required></label>'+
  '<label>Parola<input name="password" type="password" autocomplete="new-password" minlength="8" maxlength="128" required></label></div></section>';
 const form='<form class="record-form team-form">'+fields+'<div class="form-errors"></div>'+
  '<div class="form-actions"><button class="primary" type="submit">Danışman Hesabı Oluştur</button></div></form>';
 const list='<section class="card list team-list"><h2>Kayıtlı danışmanlar</h2>'+
  table(['Ad soyad','E-posta','İşlem'],people.map(p=>[esc(p.name),esc(p.email),button('Sil','data-advisor-delete='+p.id,'danger')]),'Henüz danışman hesabı oluşturulmadı.')+'</section>';
 layout('team','Ofis çalışanlarının danışman hesaplarını oluşturun.',form+list);
 const element=$('.team-form',main);
 bindPersonNames(element);
 $('.team-list',main).onclick=async e=>{
  const target=e.target.closest('[data-advisor-delete]');
  if(!target)return;
  const id=Number(target.dataset.advisorDelete);
  const person=people.find(p=>p.id===id);
  if(!person||!window.confirm(person.name+' adlı danışmanın hesabı silinsin mi? Açık oturumu da kapanacak.'))return;
  target.disabled=true;
  const errors=$('.form-errors',element);
  errors.replaceChildren();
  try{
   await api('auth/team/'+id,{method:'DELETE'});
   note('Danışman hesabı silindi.');
   await render();
  }catch(error){errors.innerHTML=errorBox(error.message);}
  finally{target.disabled=false;}
 };
 element.onsubmit=async e=>{
  e.preventDefault();
  const submit=$('[type=submit]',element);
  submit.disabled=true;
  $('.form-errors',element).replaceChildren();
  try{
   await api('auth/team',{method:'POST',data:Object.fromEntries(new FormData(element))});
   note('Danışman hesabı oluşturuldu.');
   render();
  }catch(error){$('.form-errors',element).innerHTML=errorBox(error.message);}
  finally{submit.disabled=false;}
 };
}
function drawAuth(){
 const setup=state.first;
 const mode=setup?'register':'login';
 main.innerHTML='<section class="auth-card card"><h1>'+(setup?'İlk Ofis Kurulumu':'Giriş Yap')+'</h1>'+
 '<p>'+(setup?'Bu ofisin ilk yetkili hesabını oluştur. Tek başına kullanacaksan işlerine başlamak için bu hesap yeterli.':'Ofis hesabının e-posta adresini ve parolasını gir.')+'</p>'+
 '<form class="auth-form">'+(setup?'<label>Ad soyad<input name="name" data-person-name autocomplete="name" maxlength="100" required></label>':'')+
 '<label>E-posta<input type="email" name="email" autocomplete="username" maxlength="160" required></label>'+
 '<label>Parola<input type="password" name="password" autocomplete="'+(setup?'new-password':'current-password')+'" minlength="8" maxlength="128" required></label>'+
 '<div class="auth-error"></div><button type="submit" class="primary">'+(setup?'Yetkili Hesabını Oluştur':'Giriş Yap')+'</button></form></section>';
 if(!setup){
  main.querySelector('.auth-card').insertAdjacentHTML('beforeend',
   '<p class="auth-switch">'+button('Yeni kurum kurulumu','data-office-setup','text-button')+'</p>');
  $('[data-office-setup]',main).onclick=()=>{
   main.innerHTML='<section class="auth-card card"><h1>Yeni Kurum Kurulumu</h1>'+
    '<p>Bu kurulumda bir ofis hesabı zaten var. Yeni kurum için uygulamayı o kuruma ait boş bir SQL Server veritabanıyla başlatın. İlk açılışta yetkili hesabı oluşturma formu otomatik açılır.</p>'+
    button('Girişe dön','data-back-to-login','secondary')+'</section>';
   const back=$('[data-back-to-login]',main);
   back.onclick=()=>{drawAuth();$('.auth-form input',main).focus();};
   back.focus();
  };
 }
 const form=$('form',main);
 bindPersonNames(form);
 form.onsubmit=async e=>{
  e.preventDefault();
  const submit=$('[type=submit]',form);
  submit.disabled=true;
  try{
   const {user}=await api('auth/'+mode,{method:'POST',data:Object.fromEntries(new FormData(form))});
   await signedIn(user);
  }catch(error){$('.auth-error',form).innerHTML=errorBox(error.message);}
  finally{submit.disabled=false;}
 };
}
async function signedIn(user,restore=false){
 state.user=user;
 state.locations=await api('locations');
 document.body.classList.remove('signed-out');
 $('#logout').hidden=false;
 if(restore)await render();
 else go(account()==='office'?'office':'customers');
}
async function signedOut(){
 version++;
 if(dialog.open)dialog.close();
 Object.assign(state,{user:null,notice:'',draft:null,customerOrigin:null});
 document.body.classList.add('signed-out');
 $('#logout').hidden=true;
 $('#account').textContent='';
 $('#nav').replaceChildren();
 history.replaceState(null,'',location.pathname);
 const {first}=await api('auth/session');
 state.first=first;
 drawAuth();
}
async function start(){
 try{
  const {user,first}=await api('auth/session');
  state.first=first;
  window.addEventListener('hashchange',()=>{if(location.hash==='#main')return; if(state.user)render(); else drawAuth();});
  $('.brand').onclick=e=>{e.preventDefault();if(state.user)go(account()==='office'?'office':'customers');};
  $('#logout').onclick=async ()=>{
   try{await api('auth/logout',{method:'POST'});await signedOut();}
   catch(error){main.insertAdjacentHTML('afterbegin',errorBox(error.message));}
  };
  if(user)await signedIn(user,true);
  else drawAuth();
 }catch(error){main.innerHTML=errorBox(error.message);}
}
start();





















