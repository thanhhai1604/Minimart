// Giả lập các object store v2, kiểm tra đúng mã khi lưu và thử lại sau lỗi.
const {indexedDB}=require('fake-indexeddb');
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict');
function wait(request){
    return new Promise((resolve,reject)=>{
        request.onsuccess=()=>resolve(request.result);
        request.onerror=()=>reject(request.error);
    });
}
(async()=>{
    const request=indexedDB.open('Test',2);
    const keys={
        THONGTINDONGBO:'Khoa',CABANHANG:'MaCa',HOADON:'MaHD',CHITIETHOADON:['MaHD','MaSP'],
        CHITIETTHANHTOAN:['MaHD','MaPTTT'],KHACHHANG:'MaKH',SANPHAMTONKHO:['MaST','MaSP'],
        TRAHANG:'MaTH',CHITIETTRAHANG:['MaTH','MaSP'],HANGDOIDONGBO:'key'
    };
    request.onupgradeneeded=()=>{
        for(const [name,keyPath] of Object.entries(keys))request.result.createObjectStore(name,{keyPath});
    };
    const conn=await wait(request);
    const ctx={document:{getElementById:()=>null},window:{
        miniMartDeviceUUID:'TEST',POSIndexedDB:{khoiTao:async()=>conn}
    }};
    vm.runInNewContext(fs.readFileSync(__dirname+'/../MiniMart.Web/wwwroot/js/POS/DonHangPOS.js','utf8'),ctx);
    const {store}=ctx.window.POSOrders;
    const shift={maCa:'CA',maNV:'NV',maST:'ST',maPOS:'POS'};
    const mock={
        id:'HD1',state:'done',CABANHANG:[{MaCa:'CA',MaNV:'NV',MaST:'ST',MaPOS:'POS'}],
        HOADON:[{MaCa:'CA',MaHD:'HD1',MaKH:'KH'}],
        CHITIETHOADON:[{MaHD:'HD1',MaSP:'SP',SoLuongMua:1}],
        CHITIETTHANHTOAN:[{MaHD:'HD1',MaPTTT:'TIENMAT',SoTienThanhToan:10000}],
        KHACHHANG:[{MaKH:'KH',DiemKhaDung:11}],
        SANPHAMTONKHO:[{MaST:'ST',MaSP:'SP',SoLuongTon:7}],
        TRAHANG:[],CHITIETTRAHANG:[]
    };
    const table=t=>conn.transaction(t,'readwrite').objectStore(t);
    const count=t=>wait(table(t).count());
    await wait(table('KHACHHANG').put({MaKH:'KH',DiemKhaDung:10,SoDT:'0900000000'}));
    await assert.rejects(store(shift,mock));
    await wait(table('THONGTINDONGBO').put({Khoa:'DULIEUNEN',MaST:'ST',MaPOS:'POS',UUID:'TEST',DaDongBoLanDau:true}));
    await assert.rejects(store({...shift,maNV:'NV2'},mock));
    await assert.rejects(store(shift,{...mock,CHITIETHOADON:[{MaHD:'HD2',MaSP:'SP'}]}));
    await assert.rejects(store(shift,{...mock,SANPHAMTONKHO:[{MaST:'ST'}]}));
    assert.equal(await count('HOADON'),0);
    assert.equal((await wait(table('KHACHHANG').get('KH'))).DiemKhaDung,10);
    await store(shift,mock); await store(shift,mock);
    for(const t of ['HOADON','CHITIETHOADON','CHITIETTHANHTOAN','KHACHHANG','SANPHAMTONKHO','CABANHANG'])
        assert.equal(await count(t),1);
    assert.deepEqual(await wait(table('KHACHHANG').get('KH')),{MaKH:'KH',DiemKhaDung:11,SoDT:'0900000000'});
    assert.equal(await count('HANGDOIDONGBO'),0);
    conn.close();
    console.log('PASS IndexedDB scope, atomic rollback, overwrite, customer merge, empty queue');
})().catch(e=>{console.error(e);process.exitCode=1});
