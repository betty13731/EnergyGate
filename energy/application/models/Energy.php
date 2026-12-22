<?php
class Model_Energy extends Zend_Db_Table
{
    protected $_name = 'energy';
    //protected $_primary = 'device_id';

    public function getEnergyApByDev($dts,$id)
    {
        $sql = $this->getAdapter()->select()->from(array($this->_name))
                              ->where('inquiry_datetimestamp = ?', $dts)
                              ->where('device_id = ?', $id);

	//echo $sql->__toString(); 
	//Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
	$row = $this->getAdapter()->query($sql)->fetchObject();
        if (isset($row->ap)) {
           return $row->ap;
        }
        else {
           return "-";
        }
      
    }

    public function getEnergyAnByDev($dts,$id)
    {
        $sql = $this->getAdapter()->select()->from(array($this->_name))
                              ->where('inquiry_datetimestamp = ?', $dts)
                              ->where('device_id = ?', $id);

	//echo $sql->__toString(); 
	//Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
	$row = $this->getAdapter()->query($sql)->fetchObject();
        if (isset($row->an)) {
           return $row->an;
        }
        else {
           return "-";
        }
      
    }

    public function getEnergyRpByDev($dts,$id)
    {
        $sql = $this->getAdapter()->select()->from(array($this->_name))
                              ->where('inquiry_datetimestamp = ?', $dts)
                              ->where('device_id = ?', $id);

	//echo $sql->__toString(); 
	//Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
	$row = $this->getAdapter()->query($sql)->fetchObject();
        if (isset($row->rp)) {
           return $row->rp;
        }
        else {
           return "-";
        }
      
    }

    public function getEnergyRnByDev($dts,$id)
    {
        $sql = $this->getAdapter()->select()->from(array($this->_name))
                              ->where('inquiry_datetimestamp = ?', $dts)
                              ->where('device_id = ?', $id);

	//echo $sql->__toString(); 
	//Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
	$row = $this->getAdapter()->query($sql)->fetchObject();
        if (isset($row->rn)) {
           return $row->rn;
        }
        else {
           return "-";
        }
      
    }
}