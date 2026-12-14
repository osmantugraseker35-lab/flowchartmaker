using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Akis;

internal record AppUpdate(Version Version, string Sha256) {
    const string Root="https://raw.githubusercontent.com/osmantugraseker35-lab/flowchartmaker/main/";
    static readonly HttpClient Client = new(){Timeout=TimeSpan.FromSeconds(20)};
    internal static async Task<AppUpdate> Latest() {
        using var response=await Client.GetAsync(Root+"update.json");
        AppUpdate info;
        if(response.StatusCode==HttpStatusCode.NotFound) {
            // Releases through 3.1.2 published their version and digest in the README.
            string readme=await Client.GetStringAsync(Root+"README.md");
            var version=Regex.Match(readme,@"flowchartmakerots\.exe (\d+\.\d+\.\d+) indir");
            var hash=Regex.Match(readme,@"SHA-256\D*?([0-9a-fA-F]{64})");
            if(!Version.TryParse(version.Groups[1].Value,out var v))throw new InvalidDataException();
            info=new AppUpdate(v,hash.Groups[1].Value);
        } else {
            response.EnsureSuccessStatusCode();
            info=JsonSerializer.Deserialize<AppUpdate>(await response.Content.ReadAsStringAsync());
        }
        if(info?.Version==null || !Regex.IsMatch(info.Sha256??"", "^[0-9a-fA-F]{64}$"))throw new InvalidDataException();
        return info;
    }

    internal async Task Download(string destination) {
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(5));
        using var response=await Client.GetAsync(Root+"flowchartmakerots.exe",HttpCompletionOption.ResponseHeadersRead,timeout.Token);
        response.EnsureSuccessStatusCode();
        using var data=await response.Content.ReadAsStreamAsync(timeout.Token);
        await SaveVerified(data,destination,timeout.Token);
    }

    internal async Task SaveVerified(Stream data,string destination,CancellationToken token) {
        string temp=destination+"."+Guid.NewGuid().ToString("N")+".part";
        try {
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,81920,true)) {
                await data.CopyToAsync(file,token).ConfigureAwait(false);
                file.Position=0;
                string actual=Convert.ToHexString(await SHA256.HashDataAsync(file,token).ConfigureAwait(false));
                if(!actual.Equals(Sha256,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("İndirilen dosya doğrulanamadı. Lütfen daha sonra tekrar dene.");
            }
            File.Move(temp,destination,true);
        } finally { File.Delete(temp); }
    }
}

partial class Editor {
    async Task CheckUpdates(Button button) {
        string original=button.Text;
        button.Enabled=false;
        button.Text="Kontrol ediliyor…";
        try {
            var latest=await AppUpdate.Latest();
            if(IsDisposed)return;
            var current=new Version(typeof(Editor).Assembly.GetName().Version.ToString(3));
            if(latest.Version<=current) {
                MessageBox.Show(this,$"Sürümün {current}. Daha yeni bir sürüm yok.","Güncellemeler");
                return;
            }
            if(MessageBox.Show(this,$"Yeni sürüm var ({latest.Version}). İndirilsin mi?\n\nKullandığın sürüm: {current}",
                "Güncelleme bulundu",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            using var save=new SaveFileDialog{Title="Yeni sürümü kaydet",Filter="Windows uygulaması (*.exe)|*.exe",
                FileName=$"flowchartmakerots-{latest.Version}.exe",DefaultExt="exe"};
            if(save.ShowDialog(this)!=DialogResult.OK)return;
            button.Text="İndiriliyor…";
            await latest.Download(save.FileName);
            if(!IsDisposed)MessageBox.Show(this,"Yeni sürüm indirildi ve doğrulandı.\n"+save.FileName+
                "\n\nÇalışmanı kaydet, uygulamayı kapat ve yeni dosyayı aç.","İndirme tamamlandı");
        } catch(Exception ex) when(ex is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException or JsonException or InvalidDataException) {
            if(!IsDisposed)MessageBox.Show(this,ex is InvalidDataException ? ex.Message :
                "Güncelleme tamamlanamadı. İnternet bağlantını ve kayıt konumunu kontrol edip tekrar dene.",
                "Güncellemeler",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        } finally {
            if(!button.IsDisposed){button.Text=original;button.Enabled=true;}
        }
    }
}
