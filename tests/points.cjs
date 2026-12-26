// Chạy hoàn toàn trong bộ nhớ. Không đọc chuỗi kết nối của ứng dụng.
const {PGlite}=require('@electric-sql/pglite');
const fs=require('node:fs'),assert=require('node:assert/strict');
(async()=>{
 const db=new PGlite();
 await db.exec(`CREATE TABLE "KHACHHANG" ("MaKH" varchar(20) PRIMARY KEY, "TenKH" text,"DiemTichLuy" int, "DiemSuDung" int, "DiemKhaDung" int);
 CREATE TABLE "HOADON" ("MaHD" varchar(20) PRIMARY KEY,"MaKH" text,"TongTienDonHang" numeric,"TrangThai" int);
 CREATE TABLE "TRAHANG" ("MaTH" text PRIMARY KEY,"MaHD" text,"TongTienTra" numeric);
 INSERT INTO "KHACHHANG" VALUES('KH','Thử',1000,0,1000);`);
 const script=fs.readFileSync(__dirname+'/../ThanhToanPOS.sql','utf8');
 await db.exec(script);await db.exec(script);
 const sale=async(id,total,discount=0,status=1,customer='KH')=>{
  await db.query('INSERT INTO "HOADON" VALUES ($1,$2,$3,$4)',[id,customer,total,status]);
  await db.query('INSERT INTO public."POS_DIEMHOADON"("MaHD","MaKH","TienDoiDiem") VALUES($1,$2,$3)',[id,customer,discount]);
 };
 const check=async(earned,used,balance,customer='KH')=>{
  const {rows:[r]}=await db.query('SELECT * FROM "KHACHHANG" WHERE "MaKH"=$1',[customer]);
  assert.deepEqual([r.DiemTichLuy,r.DiemSuDung,r.DiemKhaDung],[earned,used,balance]);
 };
 const state=(id,n)=>db.query('UPDATE "HOADON" SET "TrangThai"=$2 WHERE "MaHD"=$1',[id,n]);
 await sale('VL',150000,0,1,'KHVLMINIMART');await check(0,0,0,'KHVLMINIMART');
 await assert.rejects(sale('VL2',25000,20000,1,'KHVLMINIMART'));
 await sale('A',212000,100000);await check(1011,500,511);
 await state('A',1);await check(1011,500,511);
 await state('A',4);await state('A',4);await check(1000,0,1000);
 await sale('B',212000,100000,0);await check(1000,500,500);
 await state('B',1);await state('B',1);await check(1011,500,511);
 await sale('C',212000,100000,0);await check(1011,1000,11);
 await state('C',4);await check(1011,500,511);
 await sale('D',200000);await check(1031,500,531);
 await db.exec(`INSERT INTO "TRAHANG" VALUES('R1','D',28000)`);
 await state('D',2);await check(1028,500,528);
 await db.exec(`INSERT INTO "TRAHANG" VALUES('R2','D',2001)`);await check(1027,500,527);
 await db.exec(`UPDATE "TRAHANG" SET "TongTienTra"=2000 WHERE "MaTH"='R2'`);await check(1028,500,528);
 await db.exec(`DELETE FROM "TRAHANG" WHERE "MaTH"='R2'`);await check(1028,500,528);
 await assert.rejects(db.exec(`INSERT INTO "TRAHANG" VALUES('ERR','D',200000)`));
 await sale('E',100000,40000);await check(1034,700,334);
 await db.exec(`INSERT INTO "TRAHANG" VALUES('R3','E',70000)`);await check(1028,700,328);
 await db.exec(`INSERT INTO "TRAHANG" VALUES('R4','E',30000)`);await state('E',3);await check(1028,700,328);
 await assert.rejects(sale('X',500000,100000));await check(1028,700,328);
 await sale('F',9999);await check(1028,700,328);
 await sale('G',10000);await check(1029,700,329);
 await db.close();console.log('PASS SQL: guest, mixed, COD, cancel, cumulative returns, points floor, duplicates, limits.');
})().catch(e=>{console.error(e);process.exitCode=1});
