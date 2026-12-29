# Mimari

Sipariş alan, stoğu düşen ve müşteriye bildirim gönderen üç mikroservis. Servisler RabbitMQ ile haberleşir, her birinin kendi PostgreSQL veritabanı vardır.

> **Durum:** Bu dokümandaki akışların tamamı kodlandı ve denendi.

`web/` altındaki React ekranı yalnızca demo içindir ve diyagramlarda "İstemci" olarak geçer. İstekleri nginx, Order.Api ve Stock.Api'ye yönlendirir; bekleyen sipariş varken liste saniyede bir yenilenir.

## 1. Genel mimari

![Genel mimari](images/1-genel-mimari.png)

<details>
<summary>Mermaid kodu</summary>

```mermaid
flowchart LR
    Client([İstemci]) -->|"(1) POST /orders"| Order[Order.Api]

    subgraph MQ[RabbitMQ]
        EX{{ecommerce.events<br/>topic exchange}}
        Q1[[stock.decrease]]
        Q2[[order.stock-result]]
        Q3[[notification.send]]
        EX -->|"(3) order.created"| Q1
        EX -->|"(7) stock.decreased<br/>veya stock.rejected"| Q2
        EX -->|"(10) order.completed"| Q3
    end

    Order -->|"(2) OrderCreated<br/>(9) OrderCompleted"| EX
    Stock -->|"(6) StockDecreased<br/>veya StockRejected"| EX

    Q1 -->|"(4)"| Worker[Integration.Worker]
    Q3 -->|"(11)"| Worker
    Q2 -->|"(8)"| Order
    Worker -->|"(5) HTTP POST /stock/decrease"| Stock[Stock.Api]
    Worker -->|"(12) HTTP POST /notifications"| Notification[Notification.Api]

    Order --- ODB[(order_db)]
    Stock --- SDB[(stock_db)]
    Notification --- NDB[(notification_db)]
```

</details>

Oklardaki numaralar bir siparişin izlediği sırayı gösterir.

- **Mesajlar kuyruğa doğrudan yazılmaz.** Servis mesajı `ecommerce.events` exchange'ine bir routing key ile gönderir (örneğin `order.created`). Exchange, bu anahtara bağlı kuyruğa dağıtır. Gönderen servis kuyruğu ve dinleyeni bilmez. Çizimde exchange'ten çıkan okların üzerinde routing key'ler yazar.
- **Integration.Worker** kuyruktan mesajı alır ve ilgili servise HTTP isteği atar. Veritabanı ve iş mantığı yoktur. Case, stok ve bildirimin kuyruk üzerinden HTTP isteğiyle tetiklenmesini istediği için vardır.
- **Order.Api, Stock.Api'yi doğrudan çağırmaz.** Stock.Api kapalıyken de sipariş alınabilir.
- Dört uygulamanın logları Seq'te toplanır ve correlation id ile filtrelenir.

## 2. Başarılı sipariş

![Başarılı sipariş akışı](images/2-basarili-siparis.png)

<details>
<summary>Mermaid kodu</summary>

```mermaid
sequenceDiagram
    actor C as İstemci
    participant O as Order.Api
    participant R as RabbitMQ
    participant W as Worker
    participant S as Stock.Api
    participant N as Notification.Api

    C->>O: POST /orders
    Note over O: Tek transaction<br/>sipariş (Pending) + outbox
    O-->>C: 202 Accepted
    O->>R: OrderCreated
    R->>W: stock.decrease
    W->>S: POST /stock/decrease
    Note over S: Tek transaction<br/>stok düşümü + işlem kaydı + outbox
    S-->>W: 200 Decreased
    W-->>R: ack
    S->>R: StockDecreased
    R->>O: order.stock-result
    Note over O: Tek transaction<br/>Pending → Confirmed + outbox
    O-->>R: ack
    O->>R: OrderCompleted (Confirmed)
    R->>W: notification.send
    W->>N: POST /notifications
    Note over N: E-posta ve SMS gönder, kaydet
    N-->>W: 200
    W-->>R: ack
```

</details>

Çizimi sade tutmak için exchange ayrı gösterilmedi: "RabbitMQ" sütunu exchange ve kuyrukların tamamıdır. Mesaj önce exchange'e gider, sonra kuyruktan tüketilir.

**Sıralama notu:** Çizim olası bir akışı gösterir. Kesin olan, mesajın commit'ten sonra yayınlanmasıdır. Outbox yayıncısı ayrı çalıştığı için `OrderCreated` 202 cevabından, `StockDecreased` da Worker'a dönen 200'den önce yayınlanabilir. Bu sorun çıkarmaz: Order.Api stok sonucunu HTTP cevabından değil, mesajdan öğrenir.

## 3. Stok yetersiz

![Stok yetersiz akışı](images/3-stok-yetersiz.png)

<details>
<summary>Mermaid kodu</summary>

```mermaid
sequenceDiagram
    actor C as İstemci
    participant O as Order.Api
    participant R as RabbitMQ
    participant W as Worker
    participant S as Stock.Api
    participant N as Notification.Api

    C->>O: POST /orders
    O-->>C: 202 Accepted
    O->>R: OrderCreated
    R->>W: stock.decrease
    W->>S: POST /stock/decrease
    Note over S: Bir ürün yetersiz<br/>savepoint'e dön, düşümler geri alınır<br/>işlem kaydı (Rejected) + outbox commit edilir
    S-->>W: 200 Rejected
    W-->>R: ack
    S->>R: StockRejected
    R->>O: order.stock-result
    Note over O: Pending → Cancelled + outbox
    O-->>R: ack
    O->>R: OrderCompleted (Cancelled)
    R->>W: notification.send
    W->>N: POST /notifications
    N-->>W: 200
    W-->>R: ack
```

</details>

Yetersiz stok bir hata değil, iş sonucudur. Bu yüzden 200 döner ve tekrar denenmez.

## 4. Sipariş durumları

![Sipariş durumları](images/4-siparis-durumlari.png)

<details>
<summary>Mermaid kodu</summary>

```mermaid
stateDiagram-v2
    [*] --> Pending: Sipariş alındı
    Pending --> Confirmed: StockDecreased
    Pending --> Cancelled: StockRejected
    Confirmed --> [*]
    Cancelled --> [*]
```

</details>

Durum yalnızca `Pending` iken değişir. Aynı stok sonucu ikinci kez gelirse hiçbir satır güncellenmez ve yeni `OrderCompleted` oluşmaz.

## 5. Kullanılan pattern'ler

| Pattern | Hangi sorunu çözüyor | Projede nerede | Alternatifi |
|---|---|---|---|
| Database per service | Servislerin birbirinin tablosuna bağımlı olması | `order_db`, `stock_db`, `notification_db` | Ortak veritabanı: daha basit, ama servisler birbirine bağlanır |
| Event-driven iletişim | Bir servis kapalıyken diğerinin de durması | `OrderCreated`, `StockDecreased`, `StockRejected`, `OrderCompleted` | Doğrudan HTTP: anlık cevap verir, ama iki servis aynı anda ayakta olmalı |
| Choreography saga | Birden çok servise yayılan işi tek transaction olmadan tamamlamak | Stok sonucu siparişi onaylar veya iptal eder | Orchestration: akış tek yerde görünür, ama ek bir yönetici bileşen gerekir |
| Transactional outbox | Veri kaydedilip mesajın hiç yayınlanmaması (dual-write) | Order.Api ve Stock.Api'de `outbox_messages` | Doğrudan yayın: daha az kod, ama araya giren çökmede mesaj kaybolur |
| Idempotent consumer | Aynı mesajın iki kez gelmesi | Stokta `OrderId`, bildirimde `OrderId + Channel` unique; siparişte `Pending` koşulu | İşlenen her `MessageId`'yi ayrı tabloda tutmak |
| Retry ve dead-letter | Geçici hatalar ve işlenemeyen mesajlar | HTTP'de 1 tekrar, kuyrukta 2 beklemeli tekrar, sonra `.dead` kuyruğu | Sürekli requeue: bozuk mesaj sonsuz döngüye girer |

## 6. Tutarlılık

**Neden tek transaction kullanamıyoruz?** Sipariş ve stok ayrı veritabanlarında, mesajlar ise RabbitMQ'da. Bir PostgreSQL transaction'ı bunların hepsini kapsayamaz. Dağıtık transaction (2PC) ise servisleri birbirini beklemeye zorlar ve bu akışa fazla karmaşıklık getirir.

**Eventual consistency nasıl sağlanıyor?**
1. Her servis kendi verisini ve yayınlayacağı mesajı aynı yerel transaction'da kaydeder.
2. Outbox yayıncısı, RabbitMQ onaylayana kadar mesajı tekrar dener.
3. Tüketiciler aynı mesajı iki kez alsa da sonuç değişmez.

Outbox tek başına mutlak garanti değildir, yalnızca kayıt ile yayın arasındaki boşluğu kapatır. Kalan riskleri publisher confirm, kalıcı kuyruklar, retry ve dead-letter azaltır. Örneğin tek RabbitMQ sunucusunun diski bozulursa kuyruktaki mesajlar kaybolur.

Yani normal koşullarda mesajlar **en az bir kez** iletilir, etkisi ise tekrarda değişmez. İstisna bildirimdir: gönderimden sonra, kayıttan önce çökülürse aynı bildirim ikinci kez gidebilir.

**Sipariş hangi durumda Pending kalabilir?**

| Durum | Sonra ne olur |
|---|---|
| Akış henüz sürüyor | Normaldir, sonuç gelince değişir |
| RabbitMQ kapalı | Mesaj outbox'ta bekler, bağlantı gelince akış kendiliğinden sürer |
| Worker kapalı | Mesaj kuyrukta bekler, Worker açılınca işlenir |
| Stok isteği tüm denemelerde başarısız | Mesaj `stock.decrease.dead`'e düşer, elle müdahale gerekir |
| Order.Api stok sonucunu işleyemedi | Mesaj `order.stock-result.dead`'e düşer. Stok düşmüş olabilir, elle müdahale gerekir |

Son iki durumda sorun giderilir ve mesaj RabbitMQ panelinden ana kuyruğa geri taşınır. Tekrar işlemek güvenlidir. Bildirimin başarısız olması sipariş durumunu değiştirmez.

**Bilinen sınır:** `POST /orders` idempotent değildir. Müşteri aynı siparişi iki kez gönderirse iki ayrı `OrderId` oluşur ve stok iki kez düşer. Stoktaki tekrar koruması aynı `OrderId` için çalışır, bunu yakalamaz. Çözümü `Idempotency-Key`, sonraki adımlar arasındadır.

## 7. RabbitMQ'yu nasıl kullandık

| Özellik | Hangi sorun için |
|---|---|
| Topic exchange (`ecommerce.events`) | Yayınlayan servis, mesajı kimin dinlediğini bilmek zorunda kalmaz |
| Durable kuyruk, persistent mesaj | RabbitMQ yeniden başlarsa mesajlar kaybolmasın |
| Manuel ack | İş bitmeden uygulama çökerse mesaj yeniden teslim edilsin |
| Publisher confirm | RabbitMQ mesajı almadan outbox kaydı "gönderildi" olmasın |
| `mandatory` yayın | Hedef kuyruk yoksa mesaj sessizce kaybolmasın |
| Mesaj süresi (`Expiration`) ve `.retry` kuyruğu | Geçici hatada hemen değil, bekleyerek tekrar denensin |
| `.dead` kuyruğu | İşlenemeyen mesaj kaybolmasın, diğerlerini de engellemesin |
| Shovel eklentisi | `.dead` kuyruğundaki mesaj panelden geri taşınabilsin |

**Publisher confirm ve consumer ack farklı şeylerdir:**

| | Publisher confirm | Consumer ack |
|---|---|---|
| Kimden kime | RabbitMQ → yayınlayan | Tüketen → RabbitMQ |
| Anlamı | "Mesajın sorumluluğunu aldım" | "Bu mesajla işim bitti, kuyruktan silebilirsin" |
| Projede | OutboxPublisher; Worker ve Order.Api'nin retry/dead-letter aktarımı | Integration.Worker, Order.Api |

Confirm, mesajın işlendiğini göstermez. Kuyruğa yönlendirilemeyen mesaj `mandatory` ile yakalanır. Ack de her zaman başarı demek değildir: mesaj retry veya dead-letter kuyruğuna aktarıldıktan sonra da verilir.

| Mesaj | Routing key | Kuyruk | Tüketen |
|---|---|---|---|
| OrderCreated | `order.created` | `stock.decrease` | Worker |
| StockDecreased | `stock.decreased` | `order.stock-result` | Order.Api |
| StockRejected | `stock.rejected` | `order.stock-result` | Order.Api |
| OrderCompleted | `order.completed` | `notification.send` | Worker |

### Tekrar deneme ve dead-letter akışı

![Tekrar deneme ve dead-letter akışı](images/5-retry-ve-dead-letter.png)

<details>
<summary>Mermaid kodu</summary>

```mermaid
flowchart LR
    Main[[stock.decrease]] --> Consumer[Worker mesajı işler]
    Consumer -->|Başarılı| Ack([ack])
    Consumer -->|Geçici hata<br/>en fazla 2 kez| Retry[[stock.decrease.retry]]
    Retry -->|30 sn sonra| Main
    Consumer -->|Kalıcı hata veya<br/>tekrar hakkı bitti| Dead[[stock.decrease.dead]]
    Dead -.->|Sorun giderilince<br/>elle geri taşınır| Main
```

</details>

Diğer iki kuyruk (`order.stock-result`, `notification.send`) da aynı şekilde çalışır.

- **Geçici hata:** 5xx, 408, 429, bağlantı hatası, zaman aşımı. Beklenip tekrar denenir.
- **Kalıcı hata:** 400 gibi cevaplar, bozuk JSON, bilinmeyen mesaj türü. Beklemeden `.dead`'e gider.
- **Yetersiz stok** hata değildir, bu akışa girmez.
- Her teslimde HTTP isteği de bir kez tekrarlanır: 3 teslim x 2 istek = **en fazla 6 istek**. Worker çökerse veya mesaj elle geri taşınırsa bu sayı aşılabilir.
- Bekleme süresi ve tekrar sayısı `appsettings.json` içindeki `Retry` bölümünden gelir.

## 8. PostgreSQL'i nasıl kullandık

| Özellik | Hangi sorun için |
|---|---|
| Transaction | İş verisi ve outbox kaydı ya birlikte yazılsın ya hiç |
| Koşullu `UPDATE` (stok yeterliyse düş) | Son ürünü aynı anda iki kişi alamasın. İkinci istek satır kilidini bekler, koşulu güncel stokla yeniden kontrol eder |
| Savepoint | Yetersiz stokta düşümler geri alınsın, ama `Rejected` kaydı ve mesajı kalsın |
| Unique kısıt | Aynı sipariş stoğu iki kez düşürmesin, aynı bildirim iki kez kaydedilmesin |
| `CHECK (StockQuantity >= 0)` | Kodda hata olsa bile stok eksiye düşmesin |
| `FOR UPDATE SKIP LOCKED` | İki outbox yayıncısı aynı kaydı aynı anda almasın |
| Satırları `ProductId` sırasıyla güncellemek | İki sipariş birbirinin kilidini bekleyip deadlock oluşturmasın |

Üç veritabanı tek PostgreSQL sunucusunda durur. Servisler yalnızca kendi veritabanına bağlanır; istenirse her biri ayrı sunucuya taşınabilir. Sunucunun 100 bağlantı sınırını paylaştıkları için her servisin bağlantı havuzu 30 ile sınırlıdır.
