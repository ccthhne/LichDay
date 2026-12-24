using Microsoft.Data.Sqlite;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace LichDay;

public sealed class Store
{
    public const int Fee = 250000;
    public static Store Portable(string root,string legacy,Func<bool> confirm)
    {
        var dir=Directory.CreateDirectory(Path.Combine(root,"Data"));
        var target=Path.Combine(dir.FullName,"lich.db");
        if(!File.Exists(target) && File.Exists(legacy))
        {
            using var source=new SqliteConnection(new SqliteConnectionStringBuilder{
                DataSource=legacy,Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
            source.Open();
            using var count=source.CreateCommand();
            count.CommandText="SELECT COUNT(*) FROM lessons";
            if((long)count.ExecuteScalar()!>0 && confirm())
            {
                var temp=target+"."+Guid.NewGuid();
                try
                {
                    using(var db=new Store(temp).Open())source.BackupDatabase(db);
                    _=new Store(temp).Read();
                    File.Move(temp,target);
                }
                finally{File.Delete(temp);}
            }
        }
        return new Store(target);
    }
    readonly string connection;
    public Store(string path)
    {
        connection = new SqliteConnectionStringBuilder { DataSource=path, Pooling=false }.ToString();
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="CREATE TABLE IF NOT EXISTS lessons(day TEXT PRIMARY KEY NOT NULL, note TEXT NOT NULL, fee INTEGER NOT NULL CHECK(fee=250000))";
        cmd.ExecuteNonQuery();
    }
    SqliteConnection Open()
    {
        var db=new SqliteConnection(connection);
        db.Open();
        return db;
    }
    static string Key(DateOnly day)=>day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    public Dictionary<DateOnly,string> Read()
    {
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT day,note FROM lessons ORDER BY day";
        using var reader=cmd.ExecuteReader();
        var rows=new Dictionary<DateOnly,string>();
        while(reader.Read()) rows.Add(DateOnly.ParseExact(reader.GetString(0),"yyyy-MM-dd",CultureInfo.InvariantCulture),reader.GetString(1));
        return rows;
    }
    public static long Total(Dictionary<DateOnly,string> rows, DateOnly? month=null)
        => (long)Fee*rows.Keys.Count(d=>month is not {} m || (d.Year==m.Year && d.Month==m.Month));

    static void Write(SqliteConnection db, DateOnly day,string? note,SqliteTransaction? tx=null)
    {
        using var cmd=db.CreateCommand();
        cmd.Transaction=tx;
        cmd.Parameters.AddWithValue("$day",Key(day));
        cmd.CommandText="DELETE FROM lessons WHERE day=$day";
        if(note!=null)
        {
            cmd.CommandText="INSERT INTO lessons VALUES($day,$note,$fee) ON CONFLICT(day) DO UPDATE SET note=excluded.note";
            cmd.Parameters.AddWithValue("$note",note);
            cmd.Parameters.AddWithValue("$fee",Fee);
        }
        cmd.ExecuteNonQuery();
    }
    public void Save(DateOnly day,string note){ using var db=Open(); Write(db,day,note); }
    public void Delete(DateOnly day){ using var db=Open(); Write(db,day,null); }

    record Lesson(DateOnly Day,string Note,int Fee);
    record Backup(int Version,Lesson[] Lessons);
    public string Export()=>JsonSerializer.Serialize(new Backup(1,Read().Select(p=>new Lesson(p.Key,p.Value,Fee)).ToArray()),
        new JsonSerializerOptions { WriteIndented=true });
    public void ExportTo(string path)
    {
        var temp=path+"."+Guid.NewGuid()+".tmp";
        try
        {
            File.WriteAllText(temp,Export());
            File.Move(temp,path,true);
        }
        finally {File.Delete(temp);}
    }
    static Lesson[] Parse(string json)
    {
        var b=JsonSerializer.Deserialize<Backup>(json);
        if(b is not {Version:1, Lessons:not null} || b.Lessons.Any(x=>x==null || x.Note==null || x.Day==default || x.Fee!=Fee)
            || b.Lessons.DistinctBy(x=>x.Day).Count()!=b.Lessons.Length)
            throw new InvalidDataException("Bản sao lưu không hợp lệ hoặc có ngày trùng.");
        return b.Lessons;
    }
    public static int Preview(string json)=>Parse(json).Length;
    public void Restore(string json)
    {
        var items=Parse(json);
        using var db=Open();
        using var tx=db.BeginTransaction();
        using var clear=db.CreateCommand();
        clear.Transaction=tx;
        clear.CommandText="DELETE FROM lessons";
        clear.ExecuteNonQuery();
        foreach(var x in items) Write(db,x.Day,x.Note,tx);
        tx.Commit();
    }
}
