# E-Ticaret Sipariş Sistemi

Bu proje, bir e-ticaret platformunun sipariş sürecini mikroservis mimarisiyle ele alan bir case çalışmasıdır.

Müşteri sipariş verdiğinde sipariş hemen kabul edilir. Stok arka planda kontrol edilir, sipariş onaylanır veya iptal edilir ve müşteriye e-posta ile SMS bildirimi gönderilir.

Sipariş, stok ve bildirim ayrı servislerdir. RabbitMQ üzerinden haberleşirler ve her birinin kendi PostgreSQL veritabanı vardır. Akışı kolayca denemek için basit bir React ekranı da bulunur.

**Teknolojiler:** .NET 10, minimal API, EF Core 10, PostgreSQL, RabbitMQ, Serilog + Seq, xUnit, Docker Compose; demo ekranı için React ve TypeScript

![Genel mimari](docs/images/1-genel-mimari.png)

| Uygulama | Görevi |
|---|---|
| **Order.Api** | Siparişi alır, stok sonucuna göre onaylar veya iptal eder |
| **Stock.Api** | Stoğu düşer, sonucu yayınlar |
| **Notification.Api** | E-posta ve SMS bildirimi gönderir (gerçek gönderim yerine log yazar) |
| **Integration.Worker** | Kuyruktaki mesajı ilgili servise HTTP isteğine çevirir |

Ayrıntılar: [Mimari ve diyagramlar](docs/architecture.md) · [Karşılaşılan zorluklar](docs/challenges.md)

## Çalıştırma

Yalnızca Docker gerekir:

```
docker compose up --build -d
```

Tablolar ve örnek ürünler açılışta kendiliğinden oluşur.

İlk açılışta her API'nin logunda bir kez `__EFMigrationsHistory` ile ilgili `ERR` satırı görünür. EF Core, henüz oluşmamış migration tablosunu aradığı için yazılır ve zararsızdır.

| Adres | Ne var |
|---|---|
| http://localhost:5010 | Sipariş ekranı |
| http://localhost:5001 | Order.Api |
| http://localhost:5002 | Stock.Api |
| http://localhost:5003 | Notification.Api |
| http://localhost:15672 | RabbitMQ paneli (admin / admin) |
| http://localhost:5341 | Seq, loglar |

Integration.Worker'ın adresi yoktur; istek almaz, kuyrukları dinler.

PostgreSQL dışarıya 5433 portundan açılır (postgres / postgres). Bu parolalar yalnızca yerel geliştirme içindir.

Her şeyi verilerle birlikte silmek için: `docker compose down -v`

## Deneme

En kolay yol [sipariş ekranı](http://localhost:5010): sipariş verilir, durumu ve kalan stok canlı izlenir. API'yi doğrudan denemek için [Postman koleksiyonu](docs/postman/ECommerceMicroservices.postman_collection.json) içe aktarılabilir veya aşağıdaki komutlar kullanılabilir.

**1. Sipariş ver** (Git Bash veya Linux/macOS terminali):

```bash
curl -i -X POST http://localhost:5001/orders \
  -H "Content-Type: application/json" \
  -d '{"customerEmail":"ali@example.com","customerPhone":"+905551112233","items":[{"productId":1,"quantity":2}]}'
```

Cevap `202 Accepted` ve `Pending` durumudur. Sipariş alınmıştır, stok arka planda kontrol edilir.

**2. Sonucu öğren.** Birkaç saniye sonra durum `Confirmed` veya `Cancelled` olur:

```bash
curl http://localhost:5001/orders/{id}
```

**3. Stok yetersiz durumunu gör.** 5 numaralı ürünün stoğu 0'dır, sipariş `Cancelled` olur.

**4. Logları izle.** Cevaptaki `X-Correlation-Id` değerini Seq'te arayınca o siparişin bütün servislerdeki logları çıkar:

```
CorrelationId = 'buraya-id'
```

| Endpoint | Açıklama |
|---|---|
| `POST /orders` | Sipariş verir |
| `GET /orders?page=1&pageSize=10` | Siparişleri yeniden eskiye sayfalı listeler, durum sayılarını döner |
| `GET /orders/{id}` | Sipariş durumunu gösterir |
| `GET /products/{id}` | Ürünü ve stoğunu gösterir |
| `POST /stock/decrease` | Stok düşer (Worker çağırır) |
| `POST /notifications` | Bildirim gönderir (Worker çağırır) |

Örnek ürünler: 1 Keyboard (100), 2 Mouse (100), 3 Monitor (50), 4 Headphones (1), 5 Webcam (0)

## Testler

**Otomatik testler.** .NET 10 SDK ve çalışan Docker gerekir. Testcontainers gerçek bir PostgreSQL açar:

```
dotnet test
```

- Aynı istek iki kez gelirse stok bir kez düşer.
- Son ürünü aynı anda iki sipariş alamaz.
- Çok ürünlü siparişte biri yetersizse hiçbiri düşmez, `StockRejected` yine de oluşur.
- Aynı stok sonucu iki kez gelirse sipariş bir kez tamamlanır.
- Aynı bildirim isteği iki kez gelirse her bildirim bir kez gider.
- SMS hata verirse tekrar denemede yalnızca SMS gider.

**Yük testi.** 50 stoklu ürüne aynı anda 100 sipariş verir. Tam 50 `Confirmed`, 50 `Cancelled` ve kalan stok 0 olmazsa başarısız olur:

```
docker compose run --rm load-test
```

Test stoğu tükettiği için tekrar çalıştırmadan önce verileri sıfırlayın: `docker compose down -v` ve `docker compose up -d`. Worker'ı çoğaltarak da denenebilir: `docker compose up -d --scale integration-worker=3`

RabbitMQ'nun kapanması, servisin çökmesi gibi arıza senaryoları elle denendi. Sonuçları [zorluklar](docs/challenges.md) dosyasında.

## Kararlar

| Karar | Neden | Bedeli veya alternatifi |
|---|---|---|
| Kuyruk ile servis arasında Worker | Case, stok ve bildirimin HTTP isteğiyle tetiklenmesini istiyor | Fazladan bir uygulama. HTTP şartı olmasaydı servisler kuyruğu kendileri dinlerdi |
| Choreography saga | Üç adım için merkezi yönetici gereksiz | Adım sayısı artarsa akışı izlemek zorlaşır, orchestration düşünülür |
| Transactional outbox | Veri kaydedilip mesajın yayınlanmaması önlenir | Yayın en fazla yaklaşık 1 saniye gecikir |
| Koşullu tek `UPDATE` ile stok düşme | Son ürünü iki kişi alamaz, kilit süresi kısa | `SELECT FOR UPDATE`: iki sorgu, daha uzun kilit |
| Yetersiz stokta 200 dönmek | Hata değil iş sonucudur, tekrar denenmemeli | 4xx dönseydi Worker bunu kalıcı hata sanardı |
| Hem HTTP'de hem kuyrukta tekrar | HTTP anlık hatayı, kuyruk yaklaşık 1 dakikalık kesintiyi karşılar | En fazla 6 istek |
| RabbitMQ.Client (MassTransit değil) | Ack, confirm ve retry davranışı kodda açıkça görünür | Daha fazla kod |
| Amaca özel repository | Case istiyor; veri erişimi tek yerde | Generic repository, EF Core'u ikinci kez sarmalamak olurdu |
| Outbox kodu iki serviste ayrı | Servisler bağımsız, ortak projeye EF Core girmiyor | Küçük bir kod tekrarı |

## Arıza durumunda ne olur?

1. **RabbitMQ kapanırsa:** Sipariş alınmaya devam eder. Mesajlar outbox'ta bekler, RabbitMQ açılınca yayınlanır.
2. **Mesaj yayınlandıktan sonra uygulama çökerse:** Mesaj aynı `MessageId` ile tekrar yayınlanır. Tüketiciler idempotent olduğu için sonuç değişmez.
3. **Stok düştü ama HTTP cevabı kaybolduysa:** Worker tekrar dener, Stock.Api kayıtlı sonucu döner. Stok bir kez düşer.
4. **Bildirim başarısız olursa:** Sipariş durumu değişmez. Mesaj denemelerden sonra `notification.send.dead` kuyruğuna gider.
5. **Sipariş dead-letter'a düşerse:** Stok adımında takılan sipariş `Pending` kalır. Sorun giderildikten sonra mesaj RabbitMQ panelinde **Queues > stock.decrease.dead > Move messages** ile `stock.decrease` kuyruğuna taşınır. Tekrar işlemek güvenlidir.
6. **Outbox yayıncısı iki kopya çalışırsa:** `FOR UPDATE SKIP LOCKED` sayesinde farklı kayıtları alırlar.

## Bilinen sınırlar

- `POST /orders` idempotent değildir. Aynı sipariş iki kez gönderilirse iki sipariş oluşur.
- Bildirim gönderildikten hemen sonra, kayıt onaylanmadan çökülürse aynı bildirim ikinci kez gidebilir.
- E-posta sürekli hata verirse sıradaki SMS de gönderilmez.
- RabbitMQ ve PostgreSQL tek kopya çalışır, yedekli değildir.

## Sonraki adımlar

- `POST /orders` için `Idempotency-Key`
- Giriş ve yetkilendirme, API gateway
- Gerçek e-posta ve SMS sağlayıcısı
- Fiyat bilgisi ve ödeme adımı
- Dead-letter kuyrukları için uyarı
- Gönderilmiş outbox kayıtlarının düzenli temizlenmesi
- Migration'ların canlıda ayrı bir dağıtım adımı olarak çalıştırılması
