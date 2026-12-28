# Karşılaşılan zorluklar

Dağıtık bir sistemde mesajlaşma ve veri yönetiminin getirdiği zorluklar ve çözümlerimiz.

> **Durum:** Bu zorlukları tasarım sırasında ele aldık. Çözümler henüz kodlanmadı. Her biri ilgili adımda yazılıp test edilince "Test" satırına gerçek sonuç eklenecek.

## Mesajlaşma (RabbitMQ)

### 1. Sipariş kaydedildi ama mesaj kaybolabilir

- **Sorun:** Sipariş veritabanına yazıldıktan sonra uygulama çökerse `OrderCreated` hiç yayınlanmaz, sipariş `Pending` kalır.
- **Neden:** PostgreSQL ve RabbitMQ aynı transaction'a giremez.
- **Çözüm:** Mesajı da siparişle aynı transaction'da `outbox_messages` tablosuna yazıyoruz. Arka plandaki yayıncı, RabbitMQ onaylayınca kaydı gönderildi olarak işaretliyor.
- **Test:** Bekliyor (2. adım). RabbitMQ kapalıyken sipariş verilecek, açılınca mesajın gittiği görülecek.

### 2. RabbitMQ'nun onayı mesajın kuyruğa girdiğini göstermez

- **Sorun:** Hedef kuyruk henüz yoksa mesaj silinir, ama yayıncı yine de onay alır.
- **Neden:** Publisher confirm, mesajı exchange'in işlediğini söyler. Eşleşen kuyruk olmaması RabbitMQ için hata değildir.
- **Çözüm:** Her uygulama açılışta kuyrukları kendisi tanımlıyor. Mesajlar `mandatory` yayınlanıyor, böylece kuyruk bulunamazsa hata dönüyor.
- **Test:** Bekliyor (2. adım).

### 3. Aynı mesaj birden fazla gelebilir

- **Sorun:** Stok düştü ama HTTP cevabı kayboldu. Worker tekrar dener ve stok ikinci kez düşebilir.
- **Neden:** Gönderen taraf, işlemin mi yoksa cevabın mı kaybolduğunu bilemez. Bu yüzden mesajlar "en az bir kez" iletilir.
- **Çözüm:** Tüketiciler idempotent. Stokta `OrderId`, bildirimde `OrderId + Channel` unique. Sipariş durumu yalnızca `Pending` ise değişiyor.
- **Test:** Bekliyor (3. adım). Aynı istek iki kez gönderilecek, stok bir kez düşmeli.

### 4. Hatalı mesaj sistemi kilitleyebilir

- **Sorun:** İşlenemeyen mesaj hemen kuyruğa dönerse sonsuz döngü oluşur. HTTP ve kuyruk tekrarları da birbiriyle çarpılır.
- **Neden:** Geçici hata ile kalıcı hata aynı şekilde ele alınırsa her ikisi de sürekli denenir.
- **Çözüm:** Geçici hata beklemeli olarak en fazla iki kez daha deneniyor, sonra `.dead` kuyruğuna gidiyor (3 teslim x 2 istek = en fazla 6 HTTP isteği). Kalıcı hata doğrudan `.dead`'e gidiyor. Yetersiz stok hata sayılmıyor.
- **Test:** Bekliyor (6. adım).

## Veri yönetimi (PostgreSQL)

### 5. Sipariş ve stok tek transaction'da güncellenemez

- **Sorun:** Sipariş alınır ama stok yetersiz çıkabilir. İki veritabanı bir süre farklı şey söyler.
- **Neden:** Her servisin kendi veritabanı var.
- **Çözüm:** Sipariş `Pending` başlıyor. Stok sonucu mesajla gelince `Confirmed` veya `Cancelled` oluyor. Anlık tutarlılık yerine kısa süre sonra oluşan tutarlılığı kabul ediyoruz.
- **Test:** Bekliyor (4. adım). İki akış da uçtan uca çalıştırılacak.

### 6. Son ürünü aynı anda iki kişi almak isteyebilir

- **Sorun:** İki istek de stokta 1 ürün görür, ikisi de düşer.
- **Neden:** Önce okuyup sonra yazmak iki ayrı işlemdir, araya başka istek girebilir.
- **Çözüm:** Kontrol ve düşüm tek `UPDATE` sorgusunda, "stok yeterliyse" koşuluyla yapılıyor. PostgreSQL ikinci isteği satır kilidinde bekletiyor ve koşulu güncel stokla yeniden kontrol ediyor.
- **Test:** Bekliyor (3. adım: eşzamanlı istek testi, 7. adım: yük testi).

### 7. Düşümler geri alınmalı ama ret sonucu kaybolmamalı

- **Sorun:** Çok ürünlü siparişte ikinci ürün yetersizse ilk düşüm geri alınmalı. Ama tüm transaction geri alınırsa `StockRejected` mesajı da silinir ve sipariş `Pending` kalır.
- **Neden:** Düşümler, işlem kaydı ve outbox kaydı aynı transaction'da.
- **Çözüm:** Düşümlerden önce savepoint alıyoruz. Yetersizlikte yalnızca savepoint'e dönüyoruz, ret kaydı ve mesajı commit ediliyor.
- **Test:** Bekliyor (3. adım).

### 8. İki sipariş birbirini kilitleyebilir

- **Sorun:** Bir sipariş önce A sonra B ürününü, diğeri önce B sonra A ürününü güncellerse ikisi de birbirini bekler (deadlock).
- **Neden:** Güncellenen satır, transaction bitene kadar kilitli kalır.
- **Çözüm:** Ürünleri her zaman `ProductId` sırasıyla güncelliyoruz.
- **Test:** Bekliyor (3. adım).

## Servis sınırları

### 9. Kuyruktaki mesajı HTTP isteğine kim çevirecek?

- **Sorun:** Case, stok düşürme ve bildirimin kuyruk üzerinden HTTP isteğiyle yapılmasını istiyor. Kuyruğu dinleyip bu isteği atacak bir bileşen gerekiyor.
- **Neden:** RabbitMQ mesajı iletir ama servislere HTTP isteği atmaz. Bu işi Order.Api yapsaydı stok ve bildirim servislerini tanımak zorunda kalır, onlara bağımlı olurdu.
- **Çözüm:** Araya `Integration.Worker` koyduk. Mesajı alıyor, ilgili servise HTTP POST atıyor, başarılı cevap gelince ack veriyor. Veritabanı ve iş mantığı yok. Böylece Stock.Api ve Notification.Api kuyruk dinlemeyen, sade birer HTTP servisi olarak kalıyor.
- **Bedeli:** Fazladan bir uygulama ve bir ağ adımı. HTTP cevabı kaybolabileceği için servislerin idempotent olması şart (bkz. 3. madde).
- **Alternatifi:** Stock.Api ve Notification.Api kuyruğu kendileri dinleyebilirdi. Daha az parça olurdu, ama case'in istediği HTTP adımı kalkardı.
- **Test:** Bekliyor (4. adım). Stock.Api kapalıyken gelen mesajın kaybolmadığı görülecek.
