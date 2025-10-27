from .database import Base
from sqlalchemy import Column, Integer, String, ForeignKey, JSON, Boolean, DateTime, UniqueConstraint
from sqlalchemy.orm import relationship
from sqlalchemy.sql import func



#####    테이블 생성    #####
class Models(Base):
    __tablename__ = "MODELS"

    model_id = Column(Integer, primary_key=True, index=True)
    model_name = Column(String(50), unique=True, nullable=False, index=True)

    recipes = relationship("Recipes", back_populates="model")
    summaries = relationship("ResultSummaries", back_populates="model")

class Recipes(Base):
    __tablename__ = "RECIPES"

    recipe_id = Column(Integer, primary_key=True, index=True)
    recipe_name = Column(String(50), nullable=False)

    # FK
    model_id = Column(Integer, ForeignKey("MODELS.model_id"), nullable=False)

    # 관계
    model = relationship("Models", back_populates="recipes")
    inspection_infos = relationship("InspectionInfo", back_populates="recipe")
    inspection_runs = relationship("InspectionRuns", back_populates="recipe")

    __table_args__ = (UniqueConstraint('model_id', 'recipe_name', name='model_recipe_name'),)

class InspectionInfo(Base):
    __tablename__ = "INSPECTION_INFO"

    inspection_id = Column(Integer, primary_key=True, index=True)
    inspection_type = Column(String(50), nullable=False)
    camera_id = Column(Integer, nullable=False)
    parameters = Column(JSON, nullable=True)

    # FK
    recipe_id = Column(Integer, ForeignKey("RECIPES.recipe_id"), nullable=False)

    # 관계
    recipe = relationship("Recipes", back_populates="inspection_infos")
    results = relationship("InspectionResults", back_populates="inspection_info")

class InspectionRuns(Base):
    __tablename__ = "INSPECTION_RUNS"

    run_id = Column(Integer, primary_key=True, index=True)
    overall_result = Column(Boolean, nullable=True)
    inspection_time = Column(DateTime, default=func.now(), nullable=True)

    # FK
    recipe_id = Column(Integer, ForeignKey("RECIPES.recipe_id"), nullable=False)

    # 관계
    recipe = relationship("Recipes", back_populates="inspection_runs")
    results = relationship("InspectionResults", back_populates="inspection_run")

class InspectionResults(Base):
    __tablename__ = "INSPECTION_RESULTS"

    single_inspec_id = Column(Integer, primary_key=True, index=True)
    result = Column(Boolean, nullable=True)
    result_time = Column(DateTime, default=func.now(), nullable=True)
    details = Column(JSON, nullable=True)
    
    # FK
    run_id = Column(Integer, ForeignKey("INSPECTION_RUNS.run_id"), nullable=False)
    inspection_id = Column(Integer, ForeignKey("INSPECTION_INFO.inspection_id"), nullable=False)

    # 관계
    inspection_run = relationship("InspectionRuns", back_populates="results")
    inspection_info = relationship("InspectionInfo", back_populates="results")

class ResultSummaries(Base):
    __tablename__ = "RESULT_SUMMARIES"

    summary_id = Column(Integer, primary_key=True, index=True)
    hour = Column(DateTime, nullable=False, index=True)
    ok_count = Column(Integer, nullable=False, default=0)
    ng_count = Column(Integer, nullable=False, default=0)

    # FK
    model_id = Column(Integer, ForeignKey("MODELS.model_id"), nullable=False, index=True)

    model = relationship("Models", back_populates="summaries")

    __table_args__ = (
        UniqueConstraint('hour', 'model_id', name='hour_model'), 
    )