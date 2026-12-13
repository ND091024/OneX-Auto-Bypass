using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace Oxp3AutoBypass
{
    internal sealed class UpdateFile
    {
        internal string Target, Candidate, Previous, NewHash, OldHash;
    }

    internal sealed class UpdateRecoveryException : IOException
    {
        internal UpdateRecoveryException(string text, Exception inner) : base(text, inner) { }
    }

    internal static class UpdateFiles
    {
        internal static string Hash(string path)
        {
            if (!File.Exists(path)) return null;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }

        internal static void Publish(List<UpdateFile> files, Action verify, Action<string, string> replace)
        {
            foreach (UpdateFile f in files)
            {
                if (Hash(f.Candidate) != f.NewHash) throw new IOException(AppLang.T(681,"준비 파일이 변경되었습니다."));
                f.OldHash = Hash(f.Target);
                if (f.OldHash == null || f.OldHash == f.NewHash) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(f.Previous));
                File.Copy(f.Target, f.Previous);
                if (Hash(f.Previous) != f.OldHash) throw new IOException(AppLang.T(682,"이전 버전 백업을 검증하지 못했습니다."));
            }
            var attempted = new List<UpdateFile>();
            try
            {
                foreach (UpdateFile f in files)
                {
                    if (Hash(f.Target) != f.OldHash || Hash(f.Candidate) != f.NewHash)
                        throw new IOException(AppLang.T(683,"설치 중 대상 또는 준비 파일이 바뀌었습니다. 업데이트를 중단했습니다."));
                    if (f.OldHash == f.NewHash) continue;
                    attempted.Add(f);
                    replace(f.Candidate, f.Target);
                    if (Hash(f.Target) != f.NewHash) throw new IOException(AppLang.T(684,"교체 결과를 확인하지 못했습니다."));
                }
                verify();
            }
            catch (Exception original)
            {
                var failures = new List<Exception>();
                for (int i = attempted.Count - 1; i >= 0; i--)
                {
                    UpdateFile f = attempted[i];
                    try
                    {
                        string current = Hash(f.Target);
                        if (current == f.OldHash) continue;
                        if (current != null && current != f.NewHash) throw new IOException(AppLang.T(685,"외부에서 변경한 파일을 보존했습니다: ") + f.Target);
                        if (f.OldHash == null) File.Delete(f.Target);
                        else
                        {
                            if (Hash(f.Previous) != f.OldHash) throw new IOException(AppLang.T(686,"이전 버전 백업이 변경되었습니다."));
                            string restore = f.Previous + ".restore";
                            File.Copy(f.Previous, restore);
                            replace(restore, f.Target);
                        }
                        if (Hash(f.Target) != f.OldHash) throw new IOException(AppLang.T(687,"복원 검증 실패: ") + f.Target);
                    }
                    catch (Exception recovery) { failures.Add(recovery); }
                }
                if (failures.Count == 0) throw new IOException(AppLang.T(688,"설치에 실패해 이전 실행 파일을 유지했습니다. ") + original.Message, original);
                failures.Insert(0, original);
                throw new UpdateRecoveryException(AppLang.T(689,"설치 일부를 복원하지 못했습니다. 자동 실행하지 않았습니다."), new AggregateException(failures));
            }
        }
    }
}
