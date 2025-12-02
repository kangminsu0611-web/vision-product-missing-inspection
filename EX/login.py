import customtkinter as ctk
from tkinter import messagebox
import subprocess
import sys
import tkinter as tk

ctk.set_appearance_mode("light")
ctk.set_default_color_theme("blue")


class App(ctk.CTk):
    def __init__(self):
        super().__init__()

        self.title("삼천산업 비전 시스템")
        self.geometry("600x400")

        self.login_frame = LoginFrame(self)
        self.login_frame.pack(fill="both", expand=True)

    def open_main_system(self):
        """main.py 실행 (새 창으로)"""
        try:
            # Python 실행 경로 사용해서 main.py 실행
            subprocess.Popen([sys.executable, "main.py"])
            self.destroy()  # 로그인 창 닫기
        except Exception as e:
            messagebox.showerror("오류", f"메인 시스템 실행 실패:\n{e}")


class LoginFrame(ctk.CTkFrame):
    def __init__(self, master):
        super().__init__(master)

        self.users = {
            "admin": "admin123",
            "operator": "operator123",
            "manager": "manager123",
            "user": "user123"
        }

        ctk.CTkLabel(self, text="SAMCHEON", font=ctk.CTkFont(size=28, weight="bold")).pack(pady=40)
        ctk.CTkLabel(self, text="아이디").pack()
        self.username_entry = ctk.CTkEntry(self, width=250)
        self.username_entry.pack(pady=5)

        ctk.CTkLabel(self, text="비밀번호").pack()
        self.password_entry = ctk.CTkEntry(self, width=250, show="*")
        self.password_entry.pack(pady=5)

        ctk.CTkButton(self, text="로그인", command=self.login, width=250, height=40).pack(pady=20)

    def login(self):
        username = self.username_entry.get().strip()
        password = self.password_entry.get().strip()

        if username in self.users and self.users[username] == password:
            messagebox.showinfo("로그인 성공", f"{username}님 환영합니다.")
            self.master.open_main_system()  # ✅ main.py 실행
        else:
            messagebox.showerror("로그인 실패", "아이디 또는 비밀번호가 올바르지 않습니다.")
            self.password_entry.delete(0, tk.END)
            self.password_entry.focus()


if __name__ == "__main__":
    app = App()
    app.mainloop()
