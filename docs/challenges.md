# Karşılaşılan zorluklar

Dağıtık bir sistemde mesajlaşma ve veri yönetiminin getirdiği zorluklar ve çözümlerimiz.

> İlk maddeleri tasarım sırasında öngördük ve kodlayınca denedik. 10. maddeyi (bağlantı sınırı) ise yük testi ortaya çıkardı.

## Mesajlaşma (RabbitMQ)

### 1. Sipariş kaydedildi ama mesaj kaybolabilir

- **Sorun:** Sipariş veritabanına yazıldıktan sonra uygulama çökerse `OrderCreated` hiç yayınlanmaz, sipariş `Pending` kalır.
- **Neden:** PostgreSQL ve RabbitMQ aynı transaction'a giremez.
- **Çözüm:** Mesajı da siparişle aynı transaction'da `outbox_messages` tablosuna yazıyoruz. Arka plandaki yayıncı, RabbitMQ onaylayınca kaydı gönderildi olarak işaretliyor.
- **Test:**
  - RabbitMQ kapalıyken siparişler 202 aldı ve mesajlar outbox'ta bekledi. RabbitMQ açılınca hepsi kendiliğinden yayınlandı.
  - Mesaj yayınlandıktan sonra, `SentAt` commit edilmeden uygulamayı kapattık. Açılınca mesaj **aynı MessageId ile** ikinci kez yayınlandı. Outbox tekrarı engellemez, bu yüzden tüketiciler idempotent olmalı (3. madde).
  - İki yayıncı kopyası 300 mesajı 140 + 160 olarak paylaştı, ikisinin de yayınladığı mesaj olmadı (`FOR UPDATE SKIP LOCKED`).
  - Siparişler gelmeye devam ederken RabbitMQ'yu kapattık. 30 siparişin tamamı kabul edildi. RabbitMQ açılınca servisleri yeniden başlatmadan hepsi yaklaşık 10 saniyede sonuçlandı ve stok tam 30 düştü.

### 2. RabbitMQ'nun onayı mesajın kuyruğa girdiğini göstermez

- **Sorun:** Hedef kuyruk henüz yoksa mesaj silinir, ama yayıncı yine de onay alır.
- **Neden:** Publisher confirm, mesajı exchange'in işlediğini söyler. Eşleşen kuyruk olmaması RabbitMQ için hata değildir.
- **Çözüm:** Her uygulama açılışta kuyrukları kendisi tanımlıyor. Mesajlar `mandatory` yayınlanıyor, böylece kuyruk bulunamazsa hata dönüyor.
- **Test:** `stock.decrease` kuyruğunu silip sipariş verdik. Yayın `NO_ROUTE` hatası aldı ve kayıt outbox'ta bekledi. Order.Api yeniden başlayınca kuyruk tanımlandı ve mesaj gitti.

### 3. Aynı mesaj birden fazla gelebilir

- **Sorun:** Stok düştü ama HTTP cevabı kayboldu. Worker tekrar dener ve stok ikinci kez düşebilir.
- **Neden:** Gönderen taraf, işlemin mi yoksa cevabın mı kaybolduğunu bilemez. Bu yüzden mesajlar "en az bir kez" iletilir.
- **Çözüm:** Tüketiciler idempotent. Stokta `OrderId`, bildirimde `OrderId + Channel` unique. Sipariş durumu yalnızca `Pending` ise değişiyor.
- **Test:**
  - Stok (otomatik test): aynı istek art arda iki kez geldi, stok bir kez düştü ve tek `StockDecreased` mesajı oluştu.
  - Stok (elle): aynı istek **aynı anda** 20 kez gönderildi. Hepsi 200 ve aynı sonucu aldı, stok yalnızca 1 azaldı.
  - Sipariş (elle): onaylanmış siparişe aynı `StockDecreased` üç kez, ardından bir `StockRejected` gönderildi. Durum `Confirmed` kaldı, tek `OrderCompleted` oluştu.
  - Kaybolan cevap (elle): araya koyduğumuz sahte sunucu stoğu düşürtüp Worker'a 500 döndü. Stock.Api iki kez çağrıldı, stok bir kez düştü, sipariş `Confirmed` oldu.
  - Bildirim (elle): aynı istek aynı anda 20 kez gönderildi. Bir e-posta ve bir SMS gitti.
  - Sipariş ve bildirim (otomatik test): aynı stok sonucu iki kez işlenince tek `OrderCompleted` oluşuyor, aynı bildirim isteği iki kez gelince her bildirim bir kez gidiyor.

### 4. Hatalı mesaj sistemi kilitleyebilir

- **Sorun:** İşlenemeyen mesaj hemen kuyruğa dönerse sonsuz döngü oluşur. HTTP ve kuyruk tekrarları da birbiriyle çarpılır.
- **Neden:** Geçici hata ile kalıcı hata aynı şekilde ele alınırsa her ikisi de sürekli denenir.
- **Çözüm:** Geçici hata beklemeli olarak en fazla iki kez daha deneniyor, sonra `.dead` kuyruğuna gidiyor (3 teslim x 2 istek = en fazla 6 HTTP isteği). Kalıcı hata doğrudan `.dead`'e gidiyor. Yetersiz stok hata sayılmıyor.
- **Test (elle):** Sahte bir sunucuyla gelen istekleri saydık.
  - Sürekli 500 ve 429: tam 6 istek, sonra `.dead`. Sürekli 400: tek istek, doğrudan `.dead`.
  - Stock.Api kısa süre kapalı kalınca sipariş, elle müdahale olmadan `Confirmed` oldu.
  - Stock.Api uzun süre kapalı kalınca mesaj `.dead`'e gitti. Servis açılıp mesaj geri taşınınca sipariş `Confirmed` oldu.

### 5. Bildirimin bir kısmı gidip bir kısmı gitmeyebilir

- **Sorun:** E-posta gönderildi, SMS başarısız oldu. Mesaj tekrar gelince müşteri ikinci kez e-posta alabilir.
- **Neden:** Tek mesaj iki ayrı gönderim başlatıyor. Gönderilen e-posta geri alınamaz.
- **Çözüm:** Her kanal kendi transaction'ında: önce kayıt eklenir, sonra gönderilir, en son commit edilir. Gönderim başarısızsa kayıt da geri alınır. Tekrarda kaydı olan kanal atlanır.
- **Kalan risk:** Gönderimden sonra, commit'ten önce çökülürse o bildirim ikinci kez gidebilir.
- **Test (elle):** SMS gönderimini geçici olarak bozduk. Yalnızca e-posta kaydedildi ve istek 500 döndü. Düzeltip tekrar gönderince e-posta atlandı, yalnızca SMS gitti. Bu senaryonun otomatik testi de var.

## Veri yönetimi (PostgreSQL)

### 6. Sipariş ve stok tek transaction'da güncellenemez

- **Sorun:** Sipariş alınır ama stok yetersiz çıkabilir. İki veritabanı bir süre farklı şey söyler.
- **Neden:** Her servisin kendi veritabanı var.
- **Çözüm:** Sipariş `Pending` başlıyor. Stok sonucu mesajla gelince `Confirmed` veya `Cancelled` oluyor. Anlık tutarlılık yerine kısa süre sonra oluşan tutarlılığı kabul ediyoruz.
- **Test (elle):** Stoklu sipariş yaklaşık 2,5 saniyede `Confirmed`, stoksuz sipariş `Cancelled` oldu. Gecikmenin çoğu, saniyede bir çalışan iki outbox yayıncısından geliyor.

### 7. Son ürünü aynı anda iki kişi almak isteyebilir

- **Sorun:** İki istek de stokta 1 ürün görür, ikisi de düşer.
- **Neden:** Önce okuyup sonra yazmak iki ayrı işlemdir, araya başka istek girebilir.
- **Çözüm:** Kontrol ve düşüm tek `UPDATE` sorgusunda, "stok yeterliyse" koşuluyla yapılıyor. PostgreSQL ikinci isteği satır kilidinde bekletiyor ve koşulu güncel stokla yeniden kontrol ediyor.
- **Test:** Otomatik test: stokta 1 ürün varken iki sipariş aynı anda geldi, biri `Decreased`, diğeri `Rejected` oldu. Kodu geçici olarak "önce oku, sonra yaz" haline getirince bu test başarısız oldu, yani hatayı yakalıyor. Yük testinde 50 stoklu ürüne aynı anda 100 sipariş verildi (1 ve 3 Worker ile): her seferinde tam 50 `Confirmed`, 50 `Cancelled`, kalan stok 0.

### 8. Düşümler geri alınmalı ama ret sonucu kaybolmamalı

- **Sorun:** Çok ürünlü siparişte ikinci ürün yetersizse ilk düşüm geri alınmalı. Ama tüm transaction geri alınırsa `StockRejected` mesajı da silinir ve sipariş `Pending` kalır.
- **Neden:** Düşümler, işlem kaydı ve outbox kaydı aynı transaction'da.
- **Çözüm:** Düşümlerden önce savepoint alıyoruz. Yetersizlikte yalnızca savepoint'e dönüyoruz, ret kaydı ve mesajı commit ediliyor.
- **Test:** Otomatik test: iki üründen biri yetersizdi, iki stok da değişmedi ve `StockRejected` kaydedildi. Savepoint'e dönüşü kaldırınca da, tüm transaction'ı geri alınca da test başarısız oldu.

### 9. İki sipariş birbirini kilitleyebilir

- **Sorun:** Bir sipariş önce A sonra B ürününü, diğeri önce B sonra A ürününü güncellerse ikisi de birbirini bekler (deadlock).
- **Neden:** Güncellenen satır, transaction bitene kadar kilitli kalır.
- **Çözüm:** Ürünleri her zaman `ProductId` sırasıyla güncelliyoruz.
- **Test (elle):** Yarısı A-B, yarısı B-A sırasında 400 sipariş, 40 eşzamanlı istekle gönderildi. Sıralama kaldırıldığında 363 deadlock oluştu ve 382 istek hata aldı. Sıralamayla deadlock 0, 400 isteğin tamamı başarılı.

### 10. Üç servis PostgreSQL'in bağlantı sınırını doldurdu

- **Sorun:** 3 Worker ile yapılan yük testinde PostgreSQL "too many clients already" hatası verdi. 3 bildirim ilk denemede işlenemedi ve tekrar kuyruğuna düştü.
- **Neden:** PostgreSQL varsayılan olarak en fazla 100 bağlantı kabul eder. Üç servis aynı sunucuyu paylaşıyor ve her birinin bağlantı havuzu tek başına 100'e kadar çıkabiliyordu.
- **Çözüm:** Her servisin havuzunu 30 ile sınırladık (`Maximum Pool Size=30`). Havuz doluysa istek hata almak yerine sırada bekliyor. Servisler çoğaltılırsa bu sayı yeniden hesaplanmalı.
- **Test:** Aynı test temiz veritabanında iki kez tekrarlandı. En fazla 43 bağlantı görüldü, hata oluşmadı, 100 siparişin 200 bildirimi de gitti.

## Servis sınırları

### 11. Kuyruktaki mesajı HTTP isteğine kim çevirecek?

- **Sorun:** Case, stok düşürme ve bildirimin kuyruk üzerinden HTTP isteğiyle yapılmasını istiyor. Kuyruğu dinleyip bu isteği atacak bir bileşen gerekiyor.
- **Neden:** RabbitMQ mesajı iletir ama servislere HTTP isteği atmaz. Bu işi Order.Api yapsaydı stok ve bildirim servislerini tanımak zorunda kalır, onlara bağımlı olurdu.
- **Çözüm:** Araya `Integration.Worker` koyduk. Mesajı alıyor, ilgili servise HTTP POST atıyor, başarılı cevap gelince ack veriyor. Veritabanı ve iş mantığı yok. Böylece Stock.Api ve Notification.Api kuyruk dinlemeyen, sade birer HTTP servisi olarak kalıyor.
- **Bedeli:** Fazladan bir uygulama ve bir ağ adımı. HTTP cevabı kaybolabileceği için servislerin idempotent olması şart (bkz. 3. madde).
- **Alternatifi:** Stock.Api ve Notification.Api kuyruğu kendileri dinleyebilirdi. Daha az parça olurdu, ama case'in istediği HTTP adımı kalkardı.
- **Test (elle):**
  - Stock.Api kapalıyken mesaj `stock.decrease.dead` kuyruğuna gitti, MessageId değişmedi. Servis açılınca mesaj shovel ile geri taşındı ve sipariş `Confirmed` oldu.
  - Worker kapalıyken mesaj kuyrukta bekledi, açılınca işlendi.
  - Worker HTTP isteği sürerken kapatıldı. Ack gitmediği için mesaj yeniden teslim edildi, stok bir kez düştü.
