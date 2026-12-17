export const phoneDigits = value => String(value ?? '').replace(/\D/g, '');
export const formatPhone = value => {
 const digits=phoneDigits(value);
 const local=digits.length===12&&digits.startsWith('90')?digits.slice(2):
  digits.length===11&&digits.startsWith('0')?digits.slice(1):digits;
 return [local.slice(0,3),local.slice(3,6),local.slice(6,8),local.slice(8)].filter(Boolean).join(' ');
};

export const roles = ['Kiraya Veren', 'Satan', 'Kiralayan (Kiracı)', 'Alan (Alıcı)'];
export const transactions = ['Kiralık', 'Satılık'];
export const types = ['Daire', 'Müstakil Ev', 'Villa', 'Dükkan', 'Arsa', 'Ofis'];
export const heating = ['Doğalgaz (Kombi)', 'Merkezi', 'Soba', 'Klima', 'Yerden Isıtma'];
export const rooms = ['1+0', '1+1', '2+1', '3+1', '4+1', '5+1', '6+1', '7+1', '8+1 ve üzeri'];
export const features = ['Asansör', 'Otopark', 'Balkon', 'Güvenlik'];
export const statuses = ['Aktif', 'Kiralandı', 'Satıldı', 'Pasif'];
export const minPropertyFloor = -10;
export const maxBuildingFloors = 100;
export const landExcluded = ['rooms','floor','floors','age','heating','furnished','features','dues'];
const field = (id, label, kind = 'text', required = false, options = {}) => ({id,label,kind,required,...options});
const select = (id,label,choices,required=true) => field(id,label,'select',required,{choices});
const multi = (id,label,choices,required=false) => field(id,label,'multi',required,{choices});
const num = (id,label,min,required=false,max,step=1) => field(id,label,'number',required,{min,max,step});
const place = (...ids) => ids.map(id=>field(id, {province:'İl',district:'İlçe',neighborhood:'Mahalle'}[id],'place',true));
const phone = (id,label,required=false) => field(id,label,'tel',required,{max:10, digits:10});
export const schemas = {
 office: [['İşletme bilgileri', [
  field('name','İşletme adı','text',true,{max:100}),field('officer','Yetkili adı soyadı','text',true,{max:100,lettersOnly:true}),
  field('tax','Vergi no','text',true,{max:10,digits:10}),...place('province','district'),
  field('address','Açık adres','textarea',true,{max:250}),phone('phone','Telefon',true),phone('fax','Faks'),
  field('email','E-posta','email',false,{max:100}),field('website','Web sitesi','url')
 ]]],
 customers: [['Müşteri bilgileri', [
  field('first','Ad','text',true,{max:50,lettersOnly:true}),field('last','Soyad','text',true,{max:50,lettersOnly:true}),
  phone('home','Ev telefonu'),{...phone('mobile','Cep telefonu'),requiredOnCreate:true}, field('email','E-posta','email',false,{max:100}),
  field('national','T.C. kimlik no','text',false,{max:11,digits:11,requiredOnCreate:true}),multi('roles','Müşteri rolleri',roles,true),
  select('status','Durum',['Aktif','Pasif']),field('address','Adres','textarea'),field('note','Not','textarea')
 ]]],
 properties: [
  ['Sahip ve işlem',[select('transaction','İşlem tipi',transactions),field('owner','Emlak sahibi','owner',true),select('type','Emlak türü',types)]],
  ['Fiziksel özellikler',[num('gross','Brüt m²',0.01,true,undefined,0.01),num('net','Net m²',0.01,true,undefined,0.01),
   select('rooms','Oda sayısı',rooms),num('floors','Bina kat sayısı',0,true,maxBuildingFloors),
   num('floor','Bulunduğu kat',minPropertyFloor,true,maxBuildingFloors),
   num('age','Bina yaşı',0,false,100),select('heating','Isınma türü',heating),field('furnished','Eşyalı','check'),multi('features','Ek özellikler',features)]],
  ['Konum ve fiyat',[...place('province','district','neighborhood'),field('address','Açık adres','textarea'),
   num('price','Fiyat / kira (₺)',0.01,true,undefined,0.01),num('dues','Aidat (₺)',0,false,undefined,0.01),
   select('status','Durum',statuses),field('description','Açıklama','textarea'),
   field('closureCustomer','Alıcı / kiracı','closureCustomer'),field('closureDate','İşlem tarihi','date')]]
 ],
 search: [['Arama kriterleri',[
  field('customer','Talep sahibi','customer',true),select('transaction','İşlem tipi',transactions),
  multi('type','Emlak türü',types),num('minArea','En az m²',0,false,undefined,0.01),num('maxArea','En fazla m²',0,false,undefined,0.01),
  multi('rooms','Oda sayısı',rooms),num('minPrice','En düşük fiyat (₺)',0,false,undefined,0.01),num('maxPrice','En yüksek fiyat (₺)',0,false,undefined,0.01),
  ...place('province','district').map(f=>({...f,required:false})),
  num('minFloor','Bulunduğu kat (en az)',minPropertyFloor,false,maxBuildingFloors),
  num('maxFloor','Bulunduğu kat (en fazla)',minPropertyFloor,false,maxBuildingFloors),
  num('minFloors','En az bina katı',0,false,maxBuildingFloors),num('maxFloors','En fazla bina katı',0,false,maxBuildingFloors),
  select('heating','Isınma türü',heating,false)
 ]]]
};







