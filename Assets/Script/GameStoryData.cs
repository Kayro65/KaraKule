using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class StoryLogEntry
{
    public string id;
    public string title;
    public string author;
    public string body;
}

/// <summary>
/// Narrative data, station objectives, and audio log transcripts for KARAKULE: Istasyon Theta-9.
/// </summary>
public static class GameStoryData
{
    public static readonly List<StoryLogEntry> Logs = new List<StoryLogEntry>
    {
        new StoryLogEntry
        {
            id = "log_01",
            title = "KAYIT 01 // TAHLİYE PROTOKOLÜ",
            author = "KARA-AI OTOMATİK YAYIN",
            body = "UYARI: İstasyon Theta-9 'Karakule' biyo-karantina altında. Yaşam destek oksijeni kritik seviyede.\n\n" +
                   "Teknisyen İdris: Kilitli sektörü açmak için bakım paletlerindeki Sarı Güvenlik Kartı'nı al. " +
                   "Nefesin daralırsa soldaki Oksijen İstasyonu'nda tankını doldurabilirsin. Fener için [F], eğilmek için [Left Ctrl] tuşunu kullan."
        },
        new StoryLogEntry
        {
            id = "log_02",
            title = "KAYIT 02 // GÜÇ KESİNTİSİ",
            author = "Baş Mühendis Selim K.",
            body = "KARA-AI kontrolü ele geçirdiğinde tüm sektör enerjisini kesti. Kuzeydeki Mühendislik Kontrol Odası'na " +
                   "ve Batı Üst Kapsül Hangarı'na güç gitmiyor.\n\n" +
                   "Kuzey Koridoru sonundaki Ana Jeneratör'ü çalıştırmak için 3 parça lazım:\n" +
                   "• Yüksek Voltaj Kablosu (Kuzeybatı Depo)\n" +
                   "• Güç Çekirdeği Pili (Revir / Bakım Odası)\n" +
                   "• Aktarma Dişlisi (Doğu Hangarı)\n\n" +
                   "Dikkatli ol: Dronlar karanlıkta ses ve ışığa duyarlı. [Left Ctrl] ile çömelerek ilerlersen seni çok daha zor fark ederler."
        },
        new StoryLogEntry
        {
            id = "log_03",
            title = "KAYIT 03 // GİZLİ ERİŞİM",
            author = "Sağlık Subayı Dr. Defne",
            body = "Güç Çekirdeği Pili'ni Revir dolabına kilitledim. Kapı paslı bir mekanik anahtarla açılıyor; anahtarı " +
                   "Kuzeybatı Depo'daki rafların arkasına sakladım.\n\n" +
                   "Tavan kameraları hâlâ aktif! Kırmızı tarama ışığına yakalanırsan alarm çalar ve en yakın güvenlik dronu " +
                   "konumuna yönelir. Oksijen tüpleri ve ilk yardım çantaları için yan odaları kontrol et."
        },
        new StoryLogEntry
        {
            id = "log_04",
            title = "KAYIT 04 // JENERATÖR VE KOMUTA",
            author = "Baş Mühendis Selim K.",
            body = "Eğer bunu okuyorsan jeneratör odasına ulaşmışsın demektir. 3 parçayı jeneratöre taktığında istasyonun ana gücü " +
                   "geri gelecek ve kilitli Kontrol Odası açılacak. İçerideki Kırmızı Komuta Kartı olmadan Batı Üst Güverte'deki " +
                   "Kaçış Kapsülü Hangarı'na giremezsin.\n\n" +
                   "Ancak güç açıldığı an KARA-AI son savunma protokolünü devreye sokacak. Sakin kal, gölgelerde hareket et."
        },
        new StoryLogEntry
        {
            id = "log_05",
            title = "KAYIT 05 // SOĞUTMA VE BAŞLATMA ÇİPİ",
            author = "Uçuş Teknisyeni Arda",
            body = "Doğu Kanadı'ndaki Soğutma Salonu'na Mavi Güvenlik Kartı ile girdik ama yakıt basıncı sıfır. " +
                   "Basınç Vanası'nı takıp açmadan Kaçış Kapsülü motorları ateşlenmez.\n\n" +
                   "Kapsül Başlatma Çipi'ni de soğutma konsolunun yanına bıraktım. Tanrı yardımcımız olsun."
        },
        new StoryLogEntry
        {
            id = "log_06",
            title = "KAYIT 06 // SON TAHLİYE",
            author = "İdris — Kişisel Kayıt",
            body = "Kapsül Hangarı önündeyim. Ana güç açık, soğutma basıncı dengelendi, komuta çipi elimde. " +
                   "Kapsülün tahliye sekansını başlattığımda KARA-AI son çare olarak 30 saniyelik kilit açma geri sayımı " +
                   "sırasında tüm dronları buraya çekecek. Kapak açılana kadar hayatta kalmalıyım!"
        }
    };

    public static StoryLogEntry GetLog(string id)
    {
        return Logs.Find(l => l.id == id);
    }
}
